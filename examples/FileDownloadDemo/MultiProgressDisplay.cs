using Spectre.Console;
using Spectre.Console.Rendering;

namespace FileDownloadDemo;

/// <summary>
/// Thread-safe display component that renders a master progress bar
/// tracking overall file completion, plus concurrent sub-progress bars
/// for each active download slot.
///
/// Architecture:
///   - Uses a single LiveDisplay as the outermost container (golden rule)
///   - Uses ProgressBar WIDGET (IRenderable) — NOT the Progress class
///   - All shared state is protected by a Lock
///   - Build() creates a new IRenderable tree each call (no shared mutable widgets)
///
/// Thread Safety:
///   - Multiple download threads call SetSlotActive/UpdateSlot/CompleteSlot concurrently
///   - The LiveDisplay refresh loop calls Build() from its render thread
///   - The Lock ensures these never see partially-updated state
/// </summary>
public sealed class MultiProgressDisplay
{
    private readonly Lock _lock = new();
    private readonly int _totalFiles;
    private readonly int _maxConcurrent;

    // Completed tracking
    private int _completedFiles;
    private long _totalBytesDownloaded;
    private readonly List<string> _completedFileNames = [];
    private readonly DateTime _startedAt = DateTime.UtcNow;

    // Active download slots — keyed by slot index (0 to maxConcurrent-1)
    private readonly Dictionary<int, DownloadSlot> _activeSlots = [];

    // Failed files tracking
    private readonly List<(string FileName, string Error)> _failures = [];

    public MultiProgressDisplay(int totalFiles, int maxConcurrent)
    {
        _totalFiles = totalFiles;
        _maxConcurrent = maxConcurrent;
    }

    /// <summary>Mark a slot as active with a new file download.</summary>
    public void SetSlotActive(int slot, string fileName, long totalBytes)
    {
        lock (_lock)
        {
            _activeSlots[slot] = new DownloadSlot(fileName, 0, totalBytes, DateTime.UtcNow);
        }
    }

    /// <summary>Update download progress for a slot (called frequently from download threads).</summary>
    public void UpdateSlotProgress(int slot, long bytesDownloaded)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
            {
                _activeSlots[slot] = current with { BytesDownloaded = bytesDownloaded };
            }
        }
    }

    /// <summary>Mark a slot as completed and free it for the next download.</summary>
    public void CompleteSlot(int slot)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var completed))
            {
                _completedFiles++;
                _totalBytesDownloaded += completed.TotalBytes;
                _completedFileNames.Add(completed.FileName);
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
                _failures.Add((failed.FileName, error));
                _completedFiles++; // Failed files still count as "processed"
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

            // ── Section 2: Active Downloads ─────────────────────────────
            if (_activeSlots.Count > 0)
            {
                sections.Add(BuildActiveDownloadsSection());
            }

            // ── Section 3: Failures (if any) ────────────────────────────
            if (_failures.Count > 0)
            {
                sections.Add(BuildFailuresSection());
            }

            // ── Section 4: Recent Completions ───────────────────────────
            if (_completedFileNames.Count > 0)
            {
                sections.Add(BuildRecentCompletionsSection());
            }

            return new Rows(sections);
        }
    }

    /// <summary>
    /// Build a static summary suitable for rendering AFTER the live display ends.
    /// No active slots, just the final completed state.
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
        var pct = _totalFiles > 0 ? _completedFiles * 100.0 / _totalFiles : 0;
        var isFinished = _completedFiles >= _totalFiles;

        var grid = new Grid();
        grid.AddColumn(new GridColumn().NoWrap());
        grid.AddColumn(new GridColumn());
        grid.AddColumn(new GridColumn().NoWrap());

        grid.AddRow(
            new Markup($"[bold]Overall[/]  [dim]({_completedFiles}/{_totalFiles})[/]"),
            new ProgressBarWidget
            {
                Value = _completedFiles,
                MaxValue = _totalFiles,
                CompletedStyle = new Style(Color.Green),
                FinishedStyle = new Style(Color.Green, decoration: Decoration.Bold),
                RemainingStyle = new Style(Color.Grey37),
            },
            new Markup(isFinished
                ? "[bold green]100.0%[/]"
                : $"[bold green]{pct:F1}%[/]")
        );

        // Stats row
        var statsText = $"[dim]Elapsed: {elapsed:hh\\:mm\\:ss}  |  " +
                        $"Active: {_activeSlots.Count}/{_maxConcurrent}  |  " +
                        $"Downloaded: {FormatBytes(_totalBytesDownloaded)}[/]";

        if (_failures.Count > 0)
        {
            statsText += $"  |  [red]Failed: {_failures.Count}[/]";
        }

        var panel = new Panel(
            new Rows(
                grid,
                new Markup(statsText)
            ))
            .Header("[bold blue] Download Progress [/]")
            .Border(BoxBorder.Rounded)
            .BorderColor(isFinished ? Color.Green : Color.Blue)
            .Expand();

        return panel;
    }

    private IRenderable BuildActiveDownloadsSection()
    {
        var table = new Table()
            .Border(TableBorder.Simple)
            .BorderColor(Color.Grey)
            .Expand();

        table.AddColumn(new TableColumn("[dim]File[/]").Width(35).NoWrap());
        table.AddColumn(new TableColumn("[dim]Progress[/]"));
        table.AddColumn(new TableColumn("[dim]%[/]").Width(7).RightAligned());
        table.AddColumn(new TableColumn("[dim]Size[/]").Width(18).RightAligned());
        table.AddColumn(new TableColumn("[dim]Speed[/]").Width(12).RightAligned());

        foreach (var (slot, download) in _activeSlots.OrderBy(x => x.Key))
        {
            var fileName = download.FileName;
            // Truncate long filenames
            if (fileName.Length > 33)
            {
                fileName = "…" + fileName[^32..];
            }

            var barColor = download.Percentage switch
            {
                >= 90 => Color.Green,
                >= 50 => Color.Cyan1,
                >= 25 => Color.DodgerBlue1,
                _     => Color.SteelBlue,
            };

            table.AddRow(
                new Markup($"[cyan]{Markup.Escape(fileName)}[/]"),
                new ProgressBarWidget
                {
                    Value = download.BytesDownloaded,
                    MaxValue = download.TotalBytes,
                    CompletedStyle = new Style(barColor),
                    RemainingStyle = new Style(Color.Grey23),
                },
                new Markup($"[yellow]{download.Percentage:F0}%[/]"),
                new Markup($"[dim]{download.FormattedSize}[/]"),
                new Markup($"[dim]{download.FormattedSpeed}[/]")
            );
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

        foreach (var (fileName, error) in _failures)
        {
            table.AddRow(
                new Markup("[red]✗[/]"),
                new Markup($"[red]{Markup.Escape(fileName)}[/] [dim]— {Markup.Escape(error)}[/]")
            );
        }

        return table;
    }

    private IRenderable BuildRecentCompletionsSection()
    {
        // Show last few completed files
        var recent = _completedFileNames.TakeLast(3).Reverse();
        var lines = recent.Select(f =>
            new Markup($"  [green]✓[/] [dim]{Markup.Escape(f)}[/]"));

        return new Rows(lines);
    }

    private static string FormatBytes(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824.0:F2} GB",
        >= 1_048_576     => $"{bytes / 1_048_576.0:F1} MB",
        >= 1_024         => $"{bytes / 1_024.0:F1} KB",
        _                => $"{bytes} B",
    };
}
