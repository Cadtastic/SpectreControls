using Spectre.Console;
using Spectre.Console.Rendering;
using SpectreControls.Progress.Configuration;
using SpectreControls.Progress.TaskRunner;
using SpectreControls.Progress.Widgets;

namespace SpectreControls.Progress.Display;

/// <summary>
/// Thread-safe display compositor that renders a master progress bar
/// tracking overall task completion, plus concurrent sub-progress bars
/// for each active task slot — supporting both determinate and indeterminate modes.
///
/// Architecture:
///   - Uses a single LiveDisplay as the outermost container (golden rule)
///   - Uses ProgressBarWidget / IndeterminateBarWidget (IRenderable) — NOT the Progress class
///   - All shared state is protected by a Lock
///   - Build() creates a new IRenderable tree each call (no shared mutable widgets)
///
/// Thread Safety:
///   - Multiple worker threads call SetSlotActive/UpdateSlot/CompleteSlot concurrently
///   - The LiveDisplay refresh loop calls Build() from its render thread
///   - The Lock ensures these never see partially-updated state
/// </summary>
public sealed class MultiProgressDisplay
{
    private readonly Lock _lock = new();
    private readonly int _totalTasks;
    private readonly ProgressDisplayOptions _options;

    // Completed tracking
    private int _completedTasks;
    private readonly List<string> _completedTaskNames = [];
    private readonly DateTime _startedAt = DateTime.UtcNow;

    // Active task slots — keyed by slot index (0 to maxConcurrent-1)
    private readonly Dictionary<int, TaskSlot> _activeSlots = [];

    // Failed tasks tracking
    private readonly List<(string Name, string Error)> _failures = [];

    // Parsed colors (cached from options)
    private readonly Color _masterCompletedColor;
    private readonly Color _masterFinishedColor;
    private readonly Decoration _masterFinishedDecoration;
    private readonly Color _masterRemainingColor;
    private readonly Color _masterBorderColor;
    private readonly Color _masterFinishedBorderColor;
    private readonly Color _slotRemainingColor;
    private readonly Color _slotNameColor;
    private readonly (int Threshold, Color Color)[] _slotGradient;
    private readonly Color _indeterminateActiveColor;
    private readonly Color _indeterminateBackgroundColor;

    public MultiProgressDisplay(int totalTasks, ProgressDisplayOptions options)
    {
        _totalTasks = totalTasks;
        _options = options;

        // Parse and cache all colors at construction time (not per-frame)
        _masterCompletedColor = ColorParser.Parse(options.MasterBar.CompletedColor);
        _masterFinishedColor = ColorParser.Parse(options.MasterBar.FinishedColor);
        _masterFinishedDecoration = ColorParser.ParseDecoration(options.MasterBar.FinishedDecoration);
        _masterRemainingColor = ColorParser.Parse(options.MasterBar.RemainingColor);
        _masterBorderColor = ColorParser.Parse(options.MasterBar.BorderColor);
        _masterFinishedBorderColor = ColorParser.Parse(options.MasterBar.FinishedBorderColor);
        _slotRemainingColor = ColorParser.Parse(options.SlotBar.RemainingColor);
        _slotNameColor = ColorParser.Parse(options.SlotBar.NameColor);
        _indeterminateActiveColor = ColorParser.Parse(options.Indeterminate.ActiveColor);
        _indeterminateBackgroundColor = ColorParser.Parse(options.Indeterminate.BackgroundColor);

        // Build gradient lookup (sorted by threshold descending for fast matching)
        var gradientColors = options.SlotBar.ProgressGradient;
        var gradientThresholds = options.SlotBar.GradientThresholds;
        var count = Math.Min(gradientColors.Length, gradientThresholds.Length);
        var gradient = new (int, Color)[count];
        for (var i = 0; i < count; i++)
            gradient[i] = (gradientThresholds[i], ColorParser.Parse(gradientColors[i]));

        // Sort descending so we can find the first threshold <= percentage
        Array.Sort(gradient, (a, b) => b.Item1.CompareTo(a.Item1));
        _slotGradient = gradient;
    }

    /// <summary>Mark a slot as active with a new task.</summary>
    public void SetSlotActive(int slot, string name, double? totalUnits)
    {
        lock (_lock)
        {
            _activeSlots[slot] = new TaskSlot(name, 0, totalUnits, null, DateTime.UtcNow);
        }
    }

    /// <summary>Update absolute progress for a slot.</summary>
    public void UpdateSlotProgress(int slot, double progress)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
                _activeSlots[slot] = current with { Progress = progress };
        }
    }

    /// <summary>Increment progress for a slot by a delta.</summary>
    public void IncrementSlotProgress(int slot, double delta)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
                _activeSlots[slot] = current with { Progress = current.Progress + delta };
        }
    }

    /// <summary>Update the status text for a slot.</summary>
    public void UpdateSlotStatus(int slot, string status)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
                _activeSlots[slot] = current with { StatusText = status };
        }
    }

    /// <summary>Switch a slot from indeterminate to determinate mode.</summary>
    public void SetSlotTotal(int slot, double totalUnits)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
                _activeSlots[slot] = current with { TotalUnits = totalUnits };
        }
    }

    /// <summary>Mark a slot as completed and free it for the next task.</summary>
    public void CompleteSlot(int slot)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var completed))
            {
                _completedTasks++;
                _completedTaskNames.Add(completed.Name);
                _activeSlots.Remove(slot);
            }
        }
    }

    /// <summary>Mark a slot as failed. Counts toward overall progress.</summary>
    public void FailSlot(int slot, string error)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var failed))
            {
                _failures.Add((failed.Name, error));
                _completedTasks++; // Failed tasks still count as "processed"
                _activeSlots.Remove(slot);
            }
        }
    }

    /// <summary>
    /// Build a complete IRenderable tree representing the current state.
    /// Called from the LiveDisplay render loop — must be fast and consistent.
    ///
    /// Creates NEW widget instances each call to avoid thread-safety issues
    /// with mutable Spectre widgets (Table, Grid, etc. are NOT thread-safe).
    /// </summary>
    public IRenderable Build()
    {
        lock (_lock)
        {
            var sections = new List<IRenderable>();

            // ── Section 1: Master Progress ──────────────────────────────
            sections.Add(BuildMasterSection());

            // ── Section 2: Active Tasks ─────────────────────────────────
            if (_activeSlots.Count > 0)
                sections.Add(BuildActiveTasksSection());

            // ── Section 3: Failures (if any) ────────────────────────────
            if (_failures.Count > 0)
                sections.Add(BuildFailuresSection());

            // ── Section 4: Recent Completions ───────────────────────────
            if (_completedTaskNames.Count > 0)
                sections.Add(BuildRecentCompletionsSection());

            return new Rows(sections);
        }
    }

    /// <summary>
    /// Build a static summary suitable for rendering AFTER the live display ends.
    /// </summary>
    public IRenderable BuildSummary()
    {
        lock (_lock)
        {
            return BuildMasterSection();
        }
    }

    private IRenderable BuildMasterSection()
    {
        var elapsed = DateTime.UtcNow - _startedAt;
        var pct = _totalTasks > 0 ? _completedTasks * 100.0 / _totalTasks : 0;
        var isFinished = _completedTasks >= _totalTasks;

        var grid = new Grid();
        grid.AddColumn(new GridColumn().NoWrap());
        grid.AddColumn(new GridColumn());
        grid.AddColumn(new GridColumn().NoWrap());

        grid.AddRow(
            new Markup($"[bold]Overall[/]  [dim]({_completedTasks}/{_totalTasks})[/]"),
            new ProgressBarWidget
            {
                Value = _completedTasks,
                MaxValue = _totalTasks,
                CompletedStyle = new Style(_masterCompletedColor),
                FinishedStyle = new Style(_masterFinishedColor, decoration: _masterFinishedDecoration),
                RemainingStyle = new Style(_masterRemainingColor),
            },
            new Markup(isFinished
                ? $"[bold green]100.0%[/]"
                : $"[bold green]{pct:F1}%[/]")
        );

        // Stats row
        var statsText = $"[dim]Elapsed: {elapsed:hh\\:mm\\:ss}  |  " +
                        $"Active: {_activeSlots.Count}/{_options.MaxConcurrent}[/]";

        if (_failures.Count > 0)
            statsText += $"  |  [red]Failed: {_failures.Count}[/]";

        var panel = new Panel(
            new Rows(
                grid,
                new Markup(statsText)
            ))
            .Header($"[bold] {Markup.Escape(_options.PanelHeader)} [/]")
            .Border(BoxBorder.Rounded)
            .BorderColor(isFinished ? _masterFinishedBorderColor : _masterBorderColor)
            .Expand();

        return panel;
    }

    private IRenderable BuildActiveTasksSection()
    {
        var table = new Table()
            .Border(TableBorder.Simple)
            .BorderColor(Color.Grey)
            .Expand();

        table.AddColumn(new TableColumn("[dim]Task[/]").Width(_options.SlotBar.NameMaxWidth + 2).NoWrap());
        table.AddColumn(new TableColumn("[dim]Progress[/]"));
        table.AddColumn(new TableColumn("[dim]%[/]").Width(7).RightAligned());

        if (_options.ShowStatusColumn)
            table.AddColumn(new TableColumn("[dim]Status[/]").Width(20));

        foreach (var (slot, task) in _activeSlots.OrderBy(x => x.Key))
        {
            var name = task.Name;
            if (name.Length > _options.SlotBar.NameMaxWidth)
                name = "…" + name[^(_options.SlotBar.NameMaxWidth - 1)..];

            var nameMarkup = new Markup($"[{_slotNameColor}]{Markup.Escape(name)}[/]");

            IRenderable barWidget;
            string pctText;

            if (task.IsIndeterminate)
            {
                // Indeterminate: bouncing bar, no percentage
                barWidget = new IndeterminateBarWidget
                {
                    ActiveStyle = new Style(_indeterminateActiveColor),
                    BackgroundStyle = new Style(_indeterminateBackgroundColor),
                    HighlightWidth = _options.Indeterminate.HighlightWidth,
                    Speed = _options.Indeterminate.Speed,
                };
                pctText = "[dim]...[/]";
            }
            else
            {
                // Determinate: filling bar with gradient color
                var barColor = GetGradientColor(task.Percentage);
                barWidget = new ProgressBarWidget
                {
                    Value = task.Progress,
                    MaxValue = task.TotalUnits!.Value,
                    CompletedStyle = new Style(barColor),
                    RemainingStyle = new Style(_slotRemainingColor),
                };
                pctText = $"[yellow]{task.Percentage:F0}%[/]";
            }

            if (_options.ShowStatusColumn)
            {
                var statusText = task.StatusText ?? "";
                if (statusText.Length > 18)
                    statusText = statusText[..17] + "…";

                table.AddRow(
                    nameMarkup,
                    barWidget,
                    new Markup(pctText),
                    new Markup($"[dim]{Markup.Escape(statusText)}[/]")
                );
            }
            else
            {
                table.AddRow(nameMarkup, barWidget, new Markup(pctText));
            }
        }

        return table;
    }

    private IRenderable BuildFailuresSection()
    {
        var table = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .Expand();

        table.AddColumn("Icon");
        table.AddColumn("Details");

        foreach (var (name, error) in _failures)
        {
            table.AddRow(
                new Markup("[red]✗[/]"),
                new Markup($"[red]{Markup.Escape(name)}[/] [dim]— {Markup.Escape(error)}[/]")
            );
        }

        return table;
    }

    private IRenderable BuildRecentCompletionsSection()
    {
        var recent = _completedTaskNames
            .TakeLast(_options.RecentCompletionsToShow)
            .Reverse();
        var lines = recent.Select(name =>
            new Markup($"  [green]✓[/] [dim]{Markup.Escape(name)}[/]"));

        return new Rows(lines);
    }

    /// <summary>Find the gradient color for a given percentage.</summary>
    private Color GetGradientColor(double percentage)
    {
        // _slotGradient is sorted descending by threshold
        foreach (var (threshold, color) in _slotGradient)
        {
            if (percentage >= threshold)
                return color;
        }

        // Fallback: first color in the gradient (lowest threshold)
        return _slotGradient.Length > 0
            ? _slotGradient[^1].Color
            : Color.DodgerBlue1;
    }
}
