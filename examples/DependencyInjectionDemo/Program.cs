using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using SpectreControls.Progress.DependencyInjection;
using SpectreControls.Progress.TaskRunner;

// ─────────────────────────────────────────────────────────────────
// DI Demo — Shows how to use ITaskRunnerFactory with named profiles
// registered via Microsoft.Extensions.DependencyInjection
// ─────────────────────────────────────────────────────────────────

AnsiConsole.Write(new FigletText("DI Demo")
    .Color(Color.Green)
    .Centered());

// ── Build configuration ──────────────────────────────────────
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .Build();

// ── Configure DI container ───────────────────────────────────
var services = new ServiceCollection();

services.AddSpectreProgress(
        config.GetSection("ProgressDisplay"),
        profiles: ["Download", "Upload", "Search"])
    // Code-behind override: runs AFTER config binding
    .ConfigureProfile("Download", o => o.PanelHeader = "Downloading Packages...");

var provider = services.BuildServiceProvider();

// ── Resolve factory and create runners ───────────────────────
var factory = provider.GetRequiredService<ITaskRunnerFactory>();

var random = new Random(42);

// ── Demo 1: Download profile ─────────────────────────────────
AnsiConsole.MarkupLine("[bold cyan]Demo 1:[/] Download profile (5 concurrent, green bars)");
AnsiConsole.WriteLine();

var downloadTasks = Enumerable.Range(1, 20)
    .Select(i => new TaskItem(
        Name: $"package-{i:D2}.zip",
        TotalUnits: random.Next(50, 200),
        Action: async (reporter, ct) =>
        {
            var total = random.Next(50, 200);
            for (var c = 0; c < total; c++)
            {
                await Task.Delay(random.Next(10, 40), ct);
                reporter.Increment(1);
            }
        }))
    .ToList();

var downloadRunner = factory.Create("Download");
var downloadResult = await downloadRunner.RunAsync(downloadTasks);

AnsiConsole.MarkupLine($"[green]Downloads complete:[/] {downloadResult.SuccessCount} succeeded in {downloadResult.Elapsed:mm\\:ss}");
AnsiConsole.WriteLine();

// ── Demo 2: Search profile (indeterminate bars) ─────────────
AnsiConsole.MarkupLine("[bold magenta]Demo 2:[/] Search profile (8 concurrent, indeterminate bars)");
AnsiConsole.WriteLine();

var searchTerms = new[] { "sales Q1", "inventory", "returns", "shipping", "feedback",
                          "revenue", "costs", "customers", "orders", "products" };

var searchTasks = searchTerms
    .Select(term => new TaskItem(
        Name: $"Search: {term}",
        TotalUnits: null, // Indeterminate
        Action: async (reporter, ct) =>
        {
            reporter.SetStatus("querying...");
            await Task.Delay(random.Next(500, 2000), ct);
            reporter.SetStatus("done");
        }))
    .ToList();

// Create with inline override
var searchRunner = factory.Create("Search", o => o.PanelHeader = "Searching 10 Topics...");
var searchResult = await searchRunner.RunAsync(searchTasks);

AnsiConsole.MarkupLine($"[green]Searches complete:[/] {searchResult.SuccessCount} succeeded in {searchResult.Elapsed:mm\\:ss}");
AnsiConsole.WriteLine();

// ── Demo 3: Inject ConcurrentTaskRunner directly (default options) ──
AnsiConsole.MarkupLine("[bold yellow]Demo 3:[/] Default runner via direct DI injection");
AnsiConsole.WriteLine();

var defaultRunner = provider.GetRequiredService<ConcurrentTaskRunner>();
var quickTasks = Enumerable.Range(1, 5)
    .Select(i => new TaskItem($"Task {i}", TotalUnits: 50, Action: async (reporter, ct) =>
    {
        for (var c = 0; c < 50; c++)
        {
            await Task.Delay(30, ct);
            reporter.Increment(1);
        }
    }))
    .ToList();

var quickResult = await defaultRunner.RunAsync(quickTasks);
AnsiConsole.MarkupLine($"[green]Done:[/] {quickResult.SuccessCount} tasks in {quickResult.Elapsed:mm\\:ss}");
