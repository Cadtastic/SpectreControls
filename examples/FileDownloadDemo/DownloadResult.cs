namespace FileDownloadDemo;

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
