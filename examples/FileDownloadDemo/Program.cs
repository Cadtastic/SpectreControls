using Microsoft.Extensions.Configuration;
using Spectre.Console;
using SpectreControls.Progress.TaskRunner;

// ─────────────────────────────────────────────────────────────
// Simulated file download demo — 103 files, 5 concurrent slots
// Now powered by SpectreControls.Progress library
// ─────────────────────────────────────────────────────────────

AnsiConsole.Write(new FigletText("Download Demo")
    .Color(Color.Cyan1)
    .Centered());

AnsiConsole.MarkupLine("[dim]Simulating download of 103 files with 5 concurrent slots...[/]");
AnsiConsole.WriteLine();

// Load configuration from appsettings.json
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .Build();

// Generate 103 simulated files with varying sizes
var random = new Random(42);
var extensions = new[] { ".zip", ".tar.gz", ".dll", ".json", ".xml", ".png", ".dat", ".csv" };
var prefixes = new[] { "module", "package", "lib", "data", "config", "asset", "resource", "update" };

var tasks = Enumerable.Range(1, 103)
    .Select(i =>
    {
        var fileName = $"{prefixes[i % prefixes.Length]}-{i:D3}{extensions[i % extensions.Length]}";
        var totalBytes = (double)(random.NextDouble() * 50_000_000 + 500_000); // 500KB to 50MB

        return new TaskItem(
            Name: fileName,
            TotalUnits: totalBytes,
            Action: async (reporter, ct) =>
            {
                // Simulate downloading in chunks
                var chunkSize = totalBytes / random.Next(20, 50);
                double downloaded = 0;

                while (downloaded < totalBytes)
                {
                    ct.ThrowIfCancellationRequested();

                    // Simulate network latency
                    await Task.Delay(random.Next(10, 80), ct);

                    // Simulate a chunk arriving
                    var chunk = Math.Min(
                        chunkSize + random.Next(-(int)(chunkSize / 3), (int)(chunkSize / 3)),
                        totalBytes - downloaded);
                    downloaded += chunk;
                    reporter.Report(downloaded);
                    reporter.SetStatus($"{downloaded / 1_048_576:F1}/{totalBytes / 1_048_576:F1} MB");

                    // Simulate occasional slow-down
                    if (random.NextDouble() < 0.02)
                        await Task.Delay(random.Next(200, 500), ct);
                }

                // Simulate rare failures (~3% chance)
                if (random.NextDouble() < 0.03)
                    throw new IOException("Connection reset by peer");
            });
    })
    .ToList();

// Create the runner from the "Download" profile in appsettings.json,
// with a code-behind override for the panel header
var runner = ConcurrentTaskRunner.FromProfile(
    AnsiConsole.Console, config, "Download",
    o => o.PanelHeader = "Downloading 103 Packages...");

// Run all tasks
var result = await runner.RunAsync(tasks);

// ── Results Summary ─────────────────────────────────────────

AnsiConsole.WriteLine();

var summaryTable = new Table()
    .Border(TableBorder.Rounded)
    .BorderColor(Color.Blue)
    .Title("[bold]Download Summary[/]")
    .AddColumn("Metric")
    .AddColumn("Value");

summaryTable.AddRow("[green]Succeeded[/]", $"[bold green]{result.SuccessCount}[/]");
summaryTable.AddRow("[red]Failed[/]", $"[bold red]{result.FailureCount}[/]");
summaryTable.AddRow("[blue]Total[/]", $"[bold]{tasks.Count}[/]");
summaryTable.AddRow("[dim]Elapsed[/]", $"[bold]{result.Elapsed:hh\\:mm\\:ss\\.ff}[/]");

AnsiConsole.Write(summaryTable);

if (result.FailureCount > 0)
{
    AnsiConsole.WriteLine();
    AnsiConsole.MarkupLine("[red bold]Failed files:[/]");
    foreach (var (name, error) in result.Failed)
    {
        AnsiConsole.MarkupLine($"  [red]✗[/] {Markup.Escape(name)} — [dim]{Markup.Escape(error)}[/]");
    }
}

AnsiConsole.WriteLine();

if (AnsiConsole.Profile.Capabilities.Interactive)
{
    AnsiConsole.MarkupLine("[dim]Press any key to exit...[/]");
    Console.ReadKey(true);
}
