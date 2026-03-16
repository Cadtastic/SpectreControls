using SpectreControls.Progress.Display;

namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Internal IProgressReporter implementation that bridges task actions
/// to the MultiProgressDisplay's locked state methods.
///
/// Each task gets its own ProgressReporter instance bound to a specific slot.
/// All methods delegate to the display's thread-safe slot update methods.
/// </summary>
internal sealed class ProgressReporter : IProgressReporter
{
    private readonly MultiProgressDisplay _display;
    private readonly int _slot;

    public ProgressReporter(MultiProgressDisplay display, int slot)
    {
        _display = display;
        _slot = slot;
    }

    /// <inheritdoc />
    public void Report(double value)
        => _display.UpdateSlotProgress(_slot, value);

    /// <inheritdoc />
    public void Increment(double delta)
        => _display.IncrementSlotProgress(_slot, delta);

    /// <inheritdoc />
    public void SetStatus(string status)
        => _display.UpdateSlotStatus(_slot, status);

    /// <inheritdoc />
    public void SetTotal(double totalUnits)
        => _display.SetSlotTotal(_slot, totalUnits);
}
