namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Immutable snapshot of a single concurrent task slot's state.
/// New instances are created on every state change — never mutated in place.
/// </summary>
public sealed record TaskSlot(
    string Name,
    double Progress,
    double? TotalUnits,
    string? StatusText,
    DateTime StartedAt)
{
    /// <summary>True when total work is unknown (no percentage bar, shows bouncing animation).</summary>
    public bool IsIndeterminate => TotalUnits is null;

    /// <summary>Completion percentage (0-100). Returns 0 for indeterminate tasks.</summary>
    public double Percentage => TotalUnits is > 0
        ? Math.Clamp(Progress * 100.0 / TotalUnits.Value, 0, 100)
        : 0;

    /// <summary>Time elapsed since this task started.</summary>
    public TimeSpan Elapsed => DateTime.UtcNow - StartedAt;
}
