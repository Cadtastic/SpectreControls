using SpectreControls.Progress.Display;

namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Internal IProgressReporter implementation that bridges task actions
/// to the MultiProgressDisplay's locked state methods.
///
/// Each task gets its own ProgressReporter instance bound to a specific slot.
/// All methods delegate to the display's thread-safe slot update methods.
/// </summary>
internal sealed class ProgressReporter(MultiProgressDisplay display, int slot) : IProgressReporter
{
    /// <inheritdoc />
    public void Report(double value)
        => display.UpdateSlotProgress(slot, value);

    /// <inheritdoc />
    public void Increment(double delta)
        => display.IncrementSlotProgress(slot, delta);

    /// <inheritdoc />
    public void SetStatus(string status)
        => display.UpdateSlotStatus(slot, status);

    /// <inheritdoc />
    public void SetTotal(double totalUnits)
        => display.SetSlotTotal(slot, totalUnits);
}
