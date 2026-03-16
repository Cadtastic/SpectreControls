using Spectre.Console;
using SpectreControls.Progress.Configuration;
using SpectreControls.Progress.TaskRunner;

// ─────────────────────────────────────────────────────────────────
// Mixed task demo — shows determinate + indeterminate progress bars
// running concurrently: file uploads, API searches, data processing
// ─────────────────────────────────────────────────────────────────

AnsiConsole.Write(new FigletText("Mixed Tasks")
    .Color(Color.DodgerBlue1)
    .Centered());

AnsiConsole.MarkupLine("[dim]Running mixed tasks: uploads, searches, and data processing...[/]");
AnsiConsole.WriteLine();

var random = new Random(42);

var tasks = new List<TaskItem>();

// ── Determinate tasks: File uploads (known size) ─────────────
for (var i = 1; i <= 8; i++)
{
    var fileName = $"report-{i:D2}.pdf";
    var totalChunks = (double)random.Next(50, 200);
    tasks.Add(new TaskItem(
        Name: $"Upload {fileName}",
        TotalUnits: totalChunks,
        Action: async (reporter, ct) =>
        {
            for (var chunk = 0.0; chunk < totalChunks; chunk++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(random.Next(20, 60), ct);
                reporter.Increment(1);
                reporter.SetStatus($"chunk {chunk + 1:F0}/{totalChunks:F0}");
            }
        }));
}

// ── Indeterminate tasks: API searches (unknown duration) ─────
var searchTerms = new[] { "quarterly sales", "inventory levels", "customer feedback", "shipping delays", "return rates" };
foreach (var term in searchTerms)
{
    tasks.Add(new TaskItem(
        Name: $"Search: {term}",
        TotalUnits: null, // Indeterminate!
        Action: async (reporter, ct) =>
        {
            reporter.SetStatus("connecting...");
            await Task.Delay(random.Next(300, 800), ct);

            reporter.SetStatus("querying...");
            await Task.Delay(random.Next(500, 2000), ct);

            reporter.SetStatus("parsing results...");
            await Task.Delay(random.Next(200, 600), ct);

            // Simulate occasional failure
            if (random.NextDouble() < 0.15)
                throw new TimeoutException("Search timed out");
        }));
}

// ── Indeterminate → Determinate: Data processing ─────────────
// Starts indeterminate (discovering records), then switches
for (var i = 1; i <= 4; i++)
{
    var tableName = $"table_{i}";
    tasks.Add(new TaskItem(
        Name: $"Process {tableName}",
        TotalUnits: null, // Starts indeterminate
        Action: async (reporter, ct) =>
        {
            // Phase 1: Discover records (indeterminate)
            reporter.SetStatus("scanning...");
            await Task.Delay(random.Next(500, 1500), ct);

            // Phase 2: Now we know the total — switch to determinate
            var recordCount = (double)random.Next(100, 500);
            reporter.SetTotal(recordCount);
            reporter.SetStatus("processing...");

            for (var r = 0.0; r < recordCount; r++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(random.Next(5, 20), ct);
                reporter.Increment(1);

                if ((int)r % 50 == 0)
                    reporter.SetStatus($"row {r:F0}/{recordCount:F0}");
            }

            reporter.SetStatus("done");
        }));
}

// Configure with code-behind (no appsettings.json needed)
var options = new ProgressDisplayOptions
{
    MaxConcurrent = 4,
    PanelHeader = "Mixed Operations",
    RecentCompletionsToShow = 5,
    ShowStatusColumn = true,
    MasterBar = new MasterBarStyle
    {
        CompletedColor = "DodgerBlue1",
        FinishedColor = "Green",
        BorderColor = "DodgerBlue1",
    },
    Indeterminate = new IndeterminateStyle
    {
        ActiveColor = "MediumPurple1",
        Speed = 1.2,
    },
};

var runner = new ConcurrentTaskRunner(AnsiConsole.Console, options);
var result = await runner.RunAsync(tasks);

// ── Summary ─────────────────────────────────────────────────

AnsiConsole.WriteLine();
AnsiConsole.MarkupLine($"[green bold]✓ {result.SuccessCount} succeeded[/] in [bold]{result.Elapsed:mm\\:ss\\.ff}[/]");

if (result.FailureCount > 0)
{
    AnsiConsole.MarkupLine($"[red bold]✗ {result.FailureCount} failed:[/]");
    foreach (var (name, error) in result.Failed)
        AnsiConsole.MarkupLine($"    [red]{Markup.Escape(name)}[/] — [dim]{Markup.Escape(error)}[/]");
}
