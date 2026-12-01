namespace SpectreControls.Progress.Configuration;

/// <summary>Styling for indeterminate (unknown duration) progress bars.</summary>
public sealed class IndeterminateStyle
{
    public string ActiveColor { get; set; } = "DodgerBlue1";
    public string BackgroundColor { get; set; } = "Grey23";
    public int HighlightWidth { get; set; } = 4;
    public double Speed { get; set; } = 1.0;
}
