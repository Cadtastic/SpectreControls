namespace SpectreControls.Progress.Configuration;

/// <summary>Styling for individual task slot progress bars.</summary>
public sealed class SlotBarStyle
{
    /// <summary>Colors used at different progress thresholds, paired with GradientThresholds.</summary>
    public string[] ProgressGradient { get; set; } = ["SteelBlue", "DodgerBlue1", "Cyan1", "Green"];

    /// <summary>Percentage thresholds where gradient colors change. Must match ProgressGradient length.</summary>
    public int[] GradientThresholds { get; set; } = [0, 25, 50, 90];

    public string RemainingColor { get; set; } = "Grey23";
    public string NameColor { get; set; } = "Cyan";
    public int NameMaxWidth { get; set; } = 33;
}
