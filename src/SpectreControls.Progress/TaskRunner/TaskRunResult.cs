namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Thread-safe accumulator for task run results.
/// </summary>
public sealed class TaskRunResult
{
    private readonly Lock _lock = new();
    private readonly List<string> _succeeded = [];
    private readonly List<(string Name, string Error)> _failed = [];

    internal void RecordSuccess(string name)
    {
        lock (_lock) { _succeeded.Add(name); }
    }

    internal void RecordFailure(string name, string error)
    {
        lock (_lock) { _failed.Add((name, error)); }
    }

    public int SuccessCount { get { lock (_lock) { return _succeeded.Count; } } }
    public int FailureCount { get { lock (_lock) { return _failed.Count; } } }
    public IReadOnlyList<string> Succeeded { get { lock (_lock) { return [.. _succeeded]; } } }
    public IReadOnlyList<(string Name, string Error)> Failed { get { lock (_lock) { return [.. _failed]; } } }
    public TimeSpan Elapsed { get; internal set; }
}
