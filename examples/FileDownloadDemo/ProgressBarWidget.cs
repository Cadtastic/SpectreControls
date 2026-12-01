using Spectre.Console;
using Spectre.Console.Rendering;

namespace FileDownloadDemo;

/// <summary>
/// A public, standalone progress bar widget implementing IRenderable.
///
/// Spectre.Console's built-in ProgressBar is internal sealed, so you cannot
/// use it outside the Progress class. This widget provides the same visual
/// result as a composable IRenderable you can embed anywhere — Tables, Panels,
/// Grids, Rows, Layout sections, or LiveDisplay contexts.
///
/// Thread Safety:
///   This widget is NOT thread-safe for mutation. If you update Value from
///   one thread while another calls Render(), you'll get torn reads.
///   Safe pattern: create new instances per frame inside a lock, or lock
///   around both mutation and the ctx.UpdateTarget() call.
/// </summary>
public sealed class ProgressBarWidget : Renderable
{
    /// <summary>Current progress value.</summary>
    public double Value { get; set; }

    /// <summary>Maximum value (default 100).</summary>
    public double MaxValue { get; set; } = 100;

    /// <summary>Fixed width in characters. Null = fill available space.</summary>
    public int? Width { get; set; }

    /// <summary>Style for the completed portion of the bar.</summary>
    public Style CompletedStyle { get; set; } = new(Color.Green);

    /// <summary>Style for the remaining portion of the bar.</summary>
    public Style RemainingStyle { get; set; } = new(Color.Grey);

    /// <summary>Style when the bar reaches 100%.</summary>
    public Style? FinishedStyle { get; set; }

    /// <summary>Whether to show the remaining portion at all.</summary>
    public bool ShowRemaining { get; set; } = true;

    /// <summary>Character used for the completed portion.</summary>
    public char CompletedChar { get; set; } = '━';

    /// <summary>Character used for the remaining portion.</summary>
    public char RemainingChar { get; set; } = '━';

    /// <summary>Character for the leading edge (current position).</summary>
    public char? LeadChar { get; set; }

    /// <summary>ASCII fallback character for completed portion.</summary>
    public char AsciiCompletedChar { get; set; } = '=';

    /// <summary>ASCII fallback character for remaining portion.</summary>
    public char AsciiRemainingChar { get; set; } = '-';

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        var width = Width ?? maxWidth;
        return new Measurement(
            Math.Min(4, maxWidth),   // Minimum 4 chars to be useful
            Math.Min(width, maxWidth));
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var effectiveWidth = Math.Min(Width ?? maxWidth, maxWidth);
        if (effectiveWidth <= 0)
        {
            yield break;
        }

        var percentage = MaxValue > 0
            ? Math.Clamp(Value / MaxValue, 0, 1)
            : 0;

        var isFinished = percentage >= 1.0;

        // Pick characters based on Unicode support
        var completedChar = options.Unicode ? CompletedChar : AsciiCompletedChar;
        var remainingChar = options.Unicode ? RemainingChar : AsciiRemainingChar;

        // Calculate filled/empty widths
        var filledWidth = (int)Math.Round(effectiveWidth * percentage);
        var emptyWidth = effectiveWidth - filledWidth;

        // Handle lead character (the "cursor" at the edge of progress)
        var hasLead = LeadChar.HasValue && filledWidth > 0 && filledWidth < effectiveWidth;
        var mainFilledWidth = hasLead ? filledWidth - 1 : filledWidth;

        // Select style
        var completedStyle = isFinished && FinishedStyle is { } finishedStyle
            ? finishedStyle
            : CompletedStyle;

        // Render filled portion
        if (mainFilledWidth > 0)
        {
            yield return new Segment(
                new string(completedChar, mainFilledWidth),
                completedStyle);
        }

        // Render lead character
        if (hasLead)
        {
            yield return new Segment(
                LeadChar!.Value.ToString(),
                completedStyle);
        }

        // Render remaining portion
        if (emptyWidth > 0 && ShowRemaining)
        {
            yield return new Segment(
                new string(remainingChar, emptyWidth),
                RemainingStyle);
        }
    }
}
