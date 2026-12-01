namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// A task item that returns a result value.
/// </summary>
public sealed record TaskItem<TResult>(
    string Name,
    double? TotalUnits,
    Func<IProgressReporter, CancellationToken, Task<TResult>> Action);
