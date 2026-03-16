using Spectre.Console;

namespace FileDownloadDemo;

/// <summary>
/// Orchestrates concurrent file downloads with a visual multi-progress display.
///
/// Threading model:
///   - A SemaphoreSlim gates the max number of concurrent downloads
///   - Each download runs on a thread pool thread via Task.Run
///   - All display state updates go through MultiProgressDisplay's lock
///   - LiveDisplay.UpdateTarget() is called from download threads (thread-safe per Spectre docs)
///   - A dedicated refresh task ensures smooth animation even during idle periods
/// </summary>
public sealed class FileDownloader
{
    private readonly IAnsiConsole _console;
    private readonly int _maxConcurrent;
    private readonly TimeSpan _refreshRate;

    public FileDownloader(
        IAnsiConsole console,
        int maxConcurrent = 5,
        TimeSpan? refreshRate = null)
    {
        _console = console;
        _maxConcurrent = maxConcurrent;
        _refreshRate = refreshRate ?? TimeSpan.FromMilliseconds(80);
    }

    /// <summary>
    /// Download all files concurrently with a live multi-progress display.
    /// </summary>
    /// <param name="files">List of (fileName, fileSizeBytes) to download.</param>
    /// <param name="downloadAction">
    /// The actual download logic. Receives (fileName, totalBytes, progressCallback).
    /// Call progressCallback(bytesDownloaded) to report progress.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<DownloadResult> DownloadAllAsync(
        IReadOnlyList<(string FileName, long SizeBytes)> files,
        Func<string, long, Action<long>, CancellationToken, Task> downloadAction,
        CancellationToken cancellationToken = default)
    {
        var display = new MultiProgressDisplay(files.Count, _maxConcurrent);
        var result = new DownloadResult();

        // AutoClear(true) wipes the live area when done — no leftover blank lines.
        // We re-render a clean summary below after the live display ends.
        await _console.Live(display.Build())
            .AutoClear(true)
            .Overflow(VerticalOverflow.Ellipsis)
            .Cropping(VerticalOverflowCropping.Bottom)
            .StartAsync(async ctx =>
            {
                // Background refresh task for smooth animation
                using var refreshCts = CancellationTokenSource
                    .CreateLinkedTokenSource(cancellationToken);

                var refreshTask = RunRefreshLoopAsync(ctx, display, refreshCts.Token);

                try
                {
                    await RunDownloadsAsync(
                        files, display, ctx, downloadAction,
                        result, cancellationToken);
                }
                finally
                {
                    // Stop the refresh loop
                    await refreshCts.CancelAsync();
                    try { await refreshTask; }
                    catch (OperationCanceledException) { }
                }
            });

        // Render the final progress panel as static output (no extra whitespace)
        _console.Write(display.BuildSummary());

        return result;
    }

    private async Task RunDownloadsAsync(
        IReadOnlyList<(string FileName, long SizeBytes)> files,
        MultiProgressDisplay display,
        LiveDisplayContext ctx,
        Func<string, long, Action<long>, CancellationToken, Task> downloadAction,
        DownloadResult result,
        CancellationToken cancellationToken)
    {
        // Semaphore controls how many downloads run at once
        using var semaphore = new SemaphoreSlim(_maxConcurrent, _maxConcurrent);

        // Slot assignment — tracks which visual slot each concurrent download uses
        var slotPool = new SlotPool(_maxConcurrent);

        var tasks = new List<Task>();

        foreach (var (fileName, sizeBytes) in files)
        {
            // Wait for a slot to become available
            await semaphore.WaitAsync(cancellationToken);

            var capturedFileName = fileName;
            var capturedSize = sizeBytes;

            tasks.Add(Task.Run(async () =>
            {
                var slot = slotPool.Acquire();
                try
                {
                    // Activate the slot in the display
                    display.SetSlotActive(slot, capturedFileName, capturedSize);
                    ctx.UpdateTarget(display.Build());

                    // Run the actual download with progress callback
                    await downloadAction(
                        capturedFileName,
                        capturedSize,
                        bytesDownloaded =>
                        {
                            display.UpdateSlotProgress(slot, bytesDownloaded);
                            // Don't call UpdateTarget here — the refresh loop handles it
                            // This avoids excessive rendering when progress updates are rapid
                        },
                        cancellationToken);

                    // Mark complete
                    display.CompleteSlot(slot);
                    result.RecordSuccess(capturedFileName);
                    ctx.UpdateTarget(display.Build());
                }
                catch (OperationCanceledException)
                {
                    display.FailSlot(slot, "Cancelled");
                    result.RecordFailure(capturedFileName, "Cancelled");
                }
                catch (Exception ex)
                {
                    display.FailSlot(slot, ex.Message);
                    result.RecordFailure(capturedFileName, ex.Message);
                    ctx.UpdateTarget(display.Build());
                }
                finally
                {
                    slotPool.Release(slot);
                    semaphore.Release();
                }
            }, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Background refresh loop ensures smooth progress bar animation
    /// even when no download thread is actively updating.
    /// </summary>
    private async Task RunRefreshLoopAsync(
        LiveDisplayContext ctx,
        MultiProgressDisplay display,
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ctx.UpdateTarget(display.Build());
                await Task.Delay(_refreshRate, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
    }
}

/// <summary>
/// Manages a fixed pool of slot indices for concurrent downloads.
/// Thread-safe: multiple download threads acquire/release slots concurrently.
/// </summary>
internal sealed class SlotPool
{
    private readonly Lock _lock = new();
    private readonly Queue<int> _available = new();

    public SlotPool(int size)
    {
        for (var i = 0; i < size; i++)
        {
            _available.Enqueue(i);
        }
    }

    public int Acquire()
    {
        lock (_lock) { return _available.Dequeue(); }
    }

    public void Release(int slot)
    {
        lock (_lock) { _available.Enqueue(slot); }
    }
}

/// <summary>
/// Thread-safe accumulator for download results.
/// </summary>
public sealed class DownloadResult
{
    private readonly Lock _lock = new();
    private readonly List<string> _succeeded = [];
    private readonly List<(string File, string Error)> _failed = [];

    public void RecordSuccess(string fileName)
    {
        lock (_lock) { _succeeded.Add(fileName); }
    }

    public void RecordFailure(string fileName, string error)
    {
        lock (_lock) { _failed.Add((fileName, error)); }
    }

    public int SuccessCount { get { lock (_lock) { return _succeeded.Count; } } }
    public int FailureCount { get { lock (_lock) { return _failed.Count; } } }
    public IReadOnlyList<string> Succeeded { get { lock (_lock) { return [.. _succeeded]; } } }
    public IReadOnlyList<(string File, string Error)> Failed { get { lock (_lock) { return [.. _failed]; } } }
}
