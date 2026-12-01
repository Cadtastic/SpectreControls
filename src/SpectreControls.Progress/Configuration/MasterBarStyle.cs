namespace SpectreControls.Progress.Configuration;

/// <summary>Styling for the overall/master progress bar.</summary>
public sealed class MasterBarStyle
{
    public string CompletedColor { get; set; } = "Green";
    public string FinishedColor { get; set; } = "Green";
    public string FinishedDecoration { get; set; } = "Bold";
    public string RemainingColor { get; set; } = "Grey37";
    public string BorderColor { get; set; } = "Blue";
    public string FinishedBorderColor { get; set; } = "Green";
}
