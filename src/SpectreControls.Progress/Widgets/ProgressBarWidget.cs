using Spectre.Console;
using Spectre.Console.Rendering;

namespace SpectreControls.Progress.Widgets;

/// <summary>
/// A public, standalone progress bar widget implementing IRenderable.
///
/// Spectre.Console's built-in ProgressBar is internal sealed, so this provides
/// the same visual result as a composable IRenderable you can embed anywhere —
/// Tables, Panels, Grids, Rows, Layout sections, or LiveDisplay contexts.
///
/// Thread Safety:
///   NOT thread-safe for mutation. Create new instances per frame inside a lock,
///   or lock around both mutation and the ctx.UpdateTarget() call.
/// </summary>
public sealed class ProgressBarWidget : Renderable
{
    public double Value { get; set; }
    public double MaxValue { get; set; } = 100;
    public int? Width { get; set; }
    public Style CompletedStyle { get; set; } = new(Color.Green);
    public Style RemainingStyle { get; set; } = new(Color.Grey);
    public Style? FinishedStyle { get; set; }
    public bool ShowRemaining { get; set; } = true;
    public char CompletedChar { get; set; } = '━';
    public char RemainingChar { get; set; } = '━';
    public char? LeadChar { get; set; }
    public char AsciiCompletedChar { get; set; } = '=';
    public char AsciiRemainingChar { get; set; } = '-';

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

        var percentage = MaxValue > 0 ? Math.Clamp(Value / MaxValue, 0, 1) : 0;
        var isFinished = percentage >= 1.0;
        var completedChar = options.Unicode ? CompletedChar : AsciiCompletedChar;
        var remainingChar = options.Unicode ? RemainingChar : AsciiRemainingChar;
        var filledWidth = (int)Math.Round(effectiveWidth * percentage);
        var emptyWidth = effectiveWidth - filledWidth;
        var hasLead = LeadChar.HasValue && filledWidth > 0 && filledWidth < effectiveWidth;
        var mainFilledWidth = hasLead ? filledWidth - 1 : filledWidth;
        var completedStyle = isFinished && FinishedStyle is { } finishedStyle ? finishedStyle : CompletedStyle;

        if (mainFilledWidth > 0)
            yield return new Segment(new string(completedChar, mainFilledWidth), completedStyle);

        if (hasLead)
            yield return new Segment(LeadChar!.Value.ToString(), completedStyle);

        if (emptyWidth > 0 && ShowRemaining)
            yield return new Segment(new string(remainingChar, emptyWidth), RemainingStyle);
    }
}
