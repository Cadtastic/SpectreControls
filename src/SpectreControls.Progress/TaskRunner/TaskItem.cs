namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Defines a single task to be run concurrently.
///
/// <para><c>TotalUnits</c> controls the progress bar mode:</para>
/// <list type="bullet">
///   <item><c>null</c> — Indeterminate mode (bouncing bar, no percentage)</item>
///   <item><c>> 0</c> — Determinate mode (percentage bar filling from 0 to TotalUnits)</item>
/// </list>
///
/// <para>Tasks can switch from indeterminate to determinate mid-execution by calling
/// <see cref="IProgressReporter.SetTotal"/>.</para>
/// </summary>
public sealed record TaskItem(
    string Name,
    double? TotalUnits,
    Func<IProgressReporter, CancellationToken, Task> Action);

/// <summary>
/// A task item that returns a result value.
/// </summary>
public sealed record TaskItem<TResult>(
    string Name,
    double? TotalUnits,
    Func<IProgressReporter, CancellationToken, Task<TResult>> Action);
