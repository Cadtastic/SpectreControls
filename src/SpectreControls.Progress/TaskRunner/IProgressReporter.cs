namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Provides progress reporting for a single task slot.
/// Passed to task actions so they can report progress, update status text,
/// or switch from indeterminate to determinate mode mid-execution.
///
/// Thread Safety: Implementations are thread-safe — safe to call from any thread.
/// </summary>
public interface IProgressReporter
{
    /// <summary>Set absolute progress value (determinate mode).</summary>
    void Report(double value);

    /// <summary>Increment progress by a delta (determinate mode).</summary>
    void Increment(double delta);

    /// <summary>Update the status text displayed next to the progress bar.</summary>
    void SetStatus(string status);

    /// <summary>
    /// Switch from indeterminate to determinate mode by setting the total.
    /// Call this when the total work is discovered mid-task (e.g., after connecting
    /// to a server and learning the file size or result count).
    /// </summary>
    void SetTotal(double totalUnits);
}
