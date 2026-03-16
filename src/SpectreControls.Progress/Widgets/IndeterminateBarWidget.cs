using Spectre.Console;
using Spectre.Console.Rendering;

namespace SpectreControls.Progress.Widgets;

/// <summary>
/// An animated indeterminate progress bar that renders a bouncing highlight.
///
/// The animation is driven by DateTime.UtcNow so it animates naturally
/// during the refresh loop without requiring external state management.
/// Each call to Render() calculates the current position from the clock.
/// </summary>
public sealed class IndeterminateBarWidget : Renderable
{
    /// <summary>Style for the moving highlight segment.</summary>
    public Style ActiveStyle { get; set; } = new(Color.DodgerBlue1);

    /// <summary>Style for the background portion of the bar.</summary>
    public Style BackgroundStyle { get; set; } = new(Color.Grey23);

    /// <summary>Width of the moving highlight in characters.</summary>
    public int HighlightWidth { get; set; } = 4;

    /// <summary>Animation speed — cycles per second (1.0 = one full bounce per second).</summary>
    public double Speed { get; set; } = 1.0;

    /// <summary>Fixed width. Null = fill available space.</summary>
    public int? Width { get; set; }

    /// <summary>Character used for all parts of the bar.</summary>
    public char BarChar { get; set; } = '━';

    /// <summary>ASCII fallback character.</summary>
    public char AsciiBarChar { get; set; } = '=';

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        var width = Width ?? maxWidth;
        return new Measurement(Math.Min(4, maxWidth), Math.Min(width, maxWidth));
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var effectiveWidth = Math.Min(Width ?? maxWidth, maxWidth);
        if (effectiveWidth <= 0)
            yield break;

        var barChar = options.Unicode ? BarChar : AsciiBarChar;
        var highlightWidth = Math.Min(HighlightWidth, effectiveWidth);

        // Calculate bounce position from time
        // Uses a sine wave mapped to [0, effectiveWidth - highlightWidth]
        var travelDistance = effectiveWidth - highlightWidth;
        if (travelDistance <= 0)
        {
            // Bar is too narrow for highlight — just render it all as active
            yield return new Segment(new string(barChar, effectiveWidth), ActiveStyle);
            yield break;
        }

        var elapsed = DateTime.UtcNow.TimeOfDay.TotalSeconds;
        // Triangle wave: bounces linearly between 0 and 1
        var cycle = (elapsed * Speed) % 2.0;
        var normalized = cycle <= 1.0 ? cycle : 2.0 - cycle; // 0→1→0
        var position = (int)(normalized * travelDistance);

        // Clamp to valid range
        position = Math.Clamp(position, 0, travelDistance);

        // Render: [background][highlight][background]
        var beforeWidth = position;
        var afterWidth = effectiveWidth - position - highlightWidth;

        if (beforeWidth > 0)
            yield return new Segment(new string(barChar, beforeWidth), BackgroundStyle);

        yield return new Segment(new string(barChar, highlightWidth), ActiveStyle);

        if (afterWidth > 0)
            yield return new Segment(new string(barChar, afterWidth), BackgroundStyle);
    }
}
