namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Manages a fixed pool of slot indices for concurrent task visualization.
/// Thread-safe: multiple worker threads acquire/release slots concurrently.
/// </summary>
internal sealed class SlotPool
{
    private readonly Lock _lock = new();
    private readonly Queue<int> _available = new();

    public SlotPool(int size)
    {
        for (var i = 0; i < size; i++)
            _available.Enqueue(i);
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
