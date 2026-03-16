using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Spectre.Console;
using SpectreControls.Progress.Configuration;
using SpectreControls.Progress.Display;

namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Orchestrates concurrent task execution with a visual multi-progress display.
///
/// Supports any async task type — downloads, uploads, search operations, data processing —
/// via <see cref="TaskItem"/> (fire-and-forget) or <see cref="TaskItem{TResult}"/> (returns a value).
///
/// Threading model:
///   - A SemaphoreSlim gates the max number of concurrent tasks
///   - Each task runs on a thread pool thread via Task.Run
///   - All display state updates go through MultiProgressDisplay's lock
///   - LiveDisplay.UpdateTarget() is called from worker threads (thread-safe per Spectre docs)
///   - A dedicated refresh task ensures smooth animation even during idle periods
///
/// Configuration:
///   - Pass <see cref="ProgressDisplayOptions"/> directly, or
///   - Bind from IConfiguration (appsettings.json) via the static factory methods
/// </summary>
public sealed class ConcurrentTaskRunner
{
    private readonly IAnsiConsole _console;
    private readonly ProgressDisplayOptions _options;

    /// <summary>Create a runner with explicit options.</summary>
    public ConcurrentTaskRunner(IAnsiConsole console, ProgressDisplayOptions? options = null)
    {
        _console = console;
        _options = options ?? new ProgressDisplayOptions();
    }

    /// <summary>Create a runner with options bound from IConfiguration (default section).</summary>
    public ConcurrentTaskRunner(IAnsiConsole console, IConfiguration configuration, string sectionName = "ProgressDisplay")
    {
        _console = console;
        _options = ProgressDisplayOptions.FromConfiguration(configuration, sectionName);
    }

    /// <summary>
    /// Create a runner from a named profile in IConfiguration.
    /// Loads base defaults from "ProgressDisplay", then overlays the named profile.
    /// Optionally apply code-behind overrides.
    ///
    /// <example>
    /// <code>
    /// // Load "Upload" profile, override the panel header
    /// var runner = ConcurrentTaskRunner.FromProfile(
    ///     AnsiConsole.Console, config, "Upload",
    ///     o => o.PanelHeader = "Uploading Reports...");
    /// </code>
    /// </example>
    /// </summary>
    public static ConcurrentTaskRunner FromProfile(
        IAnsiConsole console,
        IConfiguration configuration,
        string profileName,
        Action<ProgressDisplayOptions>? configure = null,
        string sectionName = "ProgressDisplay")
    {
        var options = ProgressDisplayOptions.FromProfile(configuration, profileName, sectionName);
        if (configure != null)
        {
            configure(options);
        }
        return new ConcurrentTaskRunner(console, options);
    }

    /// <summary>
    /// Run all tasks concurrently with a live multi-progress display.
    /// </summary>
    public async Task<TaskRunResult> RunAsync(
        IReadOnlyList<TaskItem> tasks,
        CancellationToken cancellationToken = default)
    {
        var display = new MultiProgressDisplay(tasks.Count, _options);
        var result = new TaskRunResult();
        var sw = Stopwatch.StartNew();

        await _console.Live(display.Build())
            .AutoClear(_options.AutoClear)
            .Overflow(VerticalOverflow.Ellipsis)
            .Cropping(VerticalOverflowCropping.Bottom)
            .StartAsync(async ctx =>
            {
                using var refreshCts = CancellationTokenSource
                    .CreateLinkedTokenSource(cancellationToken);

                var refreshTask = RunRefreshLoopAsync(ctx, display, refreshCts.Token);

                try
                {
                    await RunAllTasksAsync(tasks, display, ctx, result, cancellationToken);
                }
                finally
                {
                    await refreshCts.CancelAsync();
                    try { await refreshTask; }
                    catch (OperationCanceledException) { }
                }
            });

        sw.Stop();
        result.Elapsed = sw.Elapsed;

        // Render the final summary as static output (no extra whitespace)
        _console.Write(display.BuildSummary());

        return result;
    }

    /// <summary>
    /// Run all tasks concurrently, collecting typed return values.
    /// </summary>
    public async Task<TaskRunResult<TResult>> RunAsync<TResult>(
        IReadOnlyList<TaskItem<TResult>> tasks,
        CancellationToken cancellationToken = default)
    {
        var display = new MultiProgressDisplay(tasks.Count, _options);
        var result = new TaskRunResult<TResult>();
        var sw = Stopwatch.StartNew();

        await _console.Live(display.Build())
            .AutoClear(_options.AutoClear)
            .Overflow(VerticalOverflow.Ellipsis)
            .Cropping(VerticalOverflowCropping.Bottom)
            .StartAsync(async ctx =>
            {
                using var refreshCts = CancellationTokenSource
                    .CreateLinkedTokenSource(cancellationToken);

                var refreshTask = RunRefreshLoopAsync(ctx, display, refreshCts.Token);

                try
                {
                    await RunAllTypedTasksAsync(tasks, display, ctx, result, cancellationToken);
                }
                finally
                {
                    await refreshCts.CancelAsync();
                    try { await refreshTask; }
                    catch (OperationCanceledException) { }
                }
            });

        sw.Stop();
        result.Elapsed = sw.Elapsed;

        _console.Write(display.BuildSummary());

        return result;
    }

    private async Task RunAllTasksAsync(
        IReadOnlyList<TaskItem> tasks,
        MultiProgressDisplay display,
        LiveDisplayContext ctx,
        TaskRunResult result,
        CancellationToken cancellationToken)
    {
        using var semaphore = new SemaphoreSlim(_options.MaxConcurrent, _options.MaxConcurrent);
        var slotPool = new SlotPool(_options.MaxConcurrent);
        var workerTasks = new List<Task>();

        foreach (var taskItem in tasks)
        {
            await semaphore.WaitAsync(cancellationToken);

            var captured = taskItem; // Capture for closure

            workerTasks.Add(Task.Run(async () =>
            {
                var slot = slotPool.Acquire();
                try
                {
                    display.SetSlotActive(slot, captured.Name, captured.TotalUnits);
                    ctx.UpdateTarget(display.Build());

                    var reporter = new ProgressReporter(display, slot);
                    await captured.Action(reporter, cancellationToken);

                    display.CompleteSlot(slot);
                    result.RecordSuccess(captured.Name);
                    ctx.UpdateTarget(display.Build());
                }
                catch (OperationCanceledException)
                {
                    display.FailSlot(slot, "Cancelled");
                    result.RecordFailure(captured.Name, "Cancelled");
                }
                catch (Exception ex)
                {
                    display.FailSlot(slot, ex.Message);
                    result.RecordFailure(captured.Name, ex.Message);
                    ctx.UpdateTarget(display.Build());
                }
                finally
                {
                    slotPool.Release(slot);
                    semaphore.Release();
                }
            }, cancellationToken));
        }

        await Task.WhenAll(workerTasks);
    }

    private async Task RunAllTypedTasksAsync<TResult>(
        IReadOnlyList<TaskItem<TResult>> tasks,
        MultiProgressDisplay display,
        LiveDisplayContext ctx,
        TaskRunResult<TResult> result,
        CancellationToken cancellationToken)
    {
        using var semaphore = new SemaphoreSlim(_options.MaxConcurrent, _options.MaxConcurrent);
        var slotPool = new SlotPool(_options.MaxConcurrent);
        var workerTasks = new List<Task>();

        foreach (var taskItem in tasks)
        {
            await semaphore.WaitAsync(cancellationToken);

            var captured = taskItem;

            workerTasks.Add(Task.Run(async () =>
            {
                var slot = slotPool.Acquire();
                try
                {
                    display.SetSlotActive(slot, captured.Name, captured.TotalUnits);
                    ctx.UpdateTarget(display.Build());

                    var reporter = new ProgressReporter(display, slot);
                    var taskResult = await captured.Action(reporter, cancellationToken);

                    display.CompleteSlot(slot);
                    result.RecordSuccess(captured.Name, taskResult);
                    ctx.UpdateTarget(display.Build());
                }
                catch (OperationCanceledException)
                {
                    display.FailSlot(slot, "Cancelled");
                    result.RecordFailure(captured.Name, "Cancelled");
                }
                catch (Exception ex)
                {
                    display.FailSlot(slot, ex.Message);
                    result.RecordFailure(captured.Name, ex.Message);
                    ctx.UpdateTarget(display.Build());
                }
                finally
                {
                    slotPool.Release(slot);
                    semaphore.Release();
                }
            }, cancellationToken));
        }

        await Task.WhenAll(workerTasks);
    }

    /// <summary>
    /// Background refresh loop ensures smooth progress bar animation
    /// even when no worker thread is actively updating.
    /// </summary>
    private async Task RunRefreshLoopAsync(
        LiveDisplayContext ctx,
        MultiProgressDisplay display,
        CancellationToken cancellationToken)
    {
        var refreshRate = TimeSpan.FromMilliseconds(_options.RefreshRateMs);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ctx.UpdateTarget(display.Build());
                await Task.Delay(refreshRate, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
    }
}
