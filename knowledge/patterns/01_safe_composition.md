# Safe Composition Patterns

> **CRITICAL**: `Spectre.Console.ProgressBar` is `internal sealed` — it cannot be instantiated directly
> from outside the Spectre.Console assembly. All examples in this file use `ProgressBarWidget`, a custom
> public `IRenderable` replacement. See the `ProgressBarWidget` class in the SpectreControls library,
> or create your own using the `Renderable` base class pattern shown in `02_custom_controls_guide.md`.

## The Golden Rule
**Use ONE LiveDisplay as the outermost container. Compose everything else as IRenderable trees within it.**

Never try to nest Progress inside Live, Status inside Progress, or any combination of live components. Instead, build your own rendering using the public widget APIs within a single LiveDisplay context.

## Pattern 1: Progress Bars Inside LiveDisplay

`Spectre.Console.ProgressBar` is `internal sealed` and cannot be used directly. Use `ProgressBarWidget` (a custom public `IRenderable` replacement) instead:

```csharp
await AnsiConsole.Live(new Text("Initializing..."))
    .AutoClear(false)
    .StartAsync(async ctx =>
    {
        var overallBar = new ProgressBarWidget()
        {
            Value = 0,
            MaxValue = 100,
            CompletedStyle = new Style(Color.Green),
            FinishedStyle = new Style(Color.Green, decoration: Decoration.Bold),
            RemainingStyle = new Style(Color.Grey),
        };

        var table = new Table()
            .AddColumn("Component")
            .AddColumn("Progress")
            .HideHeaders()
            .Border(TableBorder.None);

        table.AddRow(new Markup("[bold]Overall[/]"), overallBar);

        ctx.UpdateTarget(table);

        for (int i = 0; i <= 100; i++)
        {
            overallBar.Value = i;
            ctx.Refresh();
            await Task.Delay(50);
        }
    });
```

## Pattern 2: Multiple Concurrent Progress Bars

```csharp
public class DownloadTracker
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, double> _progress = new();
    private readonly Dictionary<string, double> _maxValues = new();

    public void AddTask(string name, double maxValue)
    {
        lock (_lock)
        {
            _progress[name] = 0;
            _maxValues[name] = maxValue;
        }
    }

    public void Update(string name, double value)
    {
        lock (_lock)
        {
            _progress[name] = value;
        }
    }

    public void RemoveTask(string name)
    {
        lock (_lock)
        {
            _progress.Remove(name);
            _maxValues.Remove(name);
        }
    }

    public IRenderable BuildDisplay()
    {
        lock (_lock)
        {
            var table = new Table()
                .AddColumn("Task")
                .AddColumn("Progress")
                .AddColumn("%")
                .Border(TableBorder.Rounded)
                .Expand();

            foreach (var (name, value) in _progress)
            {
                var max = _maxValues[name];
                var pct = max > 0 ? (value / max * 100) : 0;

                table.AddRow(
                    new Markup($"[blue]{Markup.Escape(name)}[/]"),
                    new ProgressBarWidget
                    {
                        Value = value,
                        MaxValue = max,
                        CompletedStyle = new Style(Color.Green),
                        RemainingStyle = new Style(Color.Grey),
                    },
                    new Markup($"[yellow]{pct:F1}%[/]")
                );
            }

            return table;
        }
    }
}
```

## Pattern 3: Master + Sub-Progress (The "103 Files" Pattern)

```csharp
public class FileDownloadDisplay
{
    private readonly Lock _lock = new();
    private int _completedFiles = 0;
    private readonly int _totalFiles;
    private readonly int _maxConcurrent;
    private readonly Dictionary<int, (string FileName, double Progress)> _activeSlots = new();

    public FileDownloadDisplay(int totalFiles, int maxConcurrent)
    {
        _totalFiles = totalFiles;
        _maxConcurrent = maxConcurrent;
    }

    public void SetSlotActive(int slot, string fileName)
    {
        lock (_lock) { _activeSlots[slot] = (fileName, 0); }
    }

    public void UpdateSlotProgress(int slot, double progress)
    {
        lock (_lock)
        {
            if (_activeSlots.TryGetValue(slot, out var current))
                _activeSlots[slot] = (current.FileName, progress);
        }
    }

    public void CompleteSlot(int slot)
    {
        lock (_lock)
        {
            _activeSlots.Remove(slot);
            _completedFiles++;
        }
    }

    public IRenderable Build()
    {
        lock (_lock)
        {
            var rows = new List<IRenderable>();

            // Master progress
            var masterTable = new Table()
                .AddColumn("").AddColumn("").AddColumn("")
                .HideHeaders().Border(TableBorder.None).Expand();

            masterTable.AddRow(
                new Markup($"[bold]Overall[/] ({_completedFiles}/{_totalFiles})"),
                new ProgressBarWidget
                {
                    Value = _completedFiles,
                    MaxValue = _totalFiles,
                    CompletedStyle = new Style(Color.Green),
                    FinishedStyle = new Style(Color.Green, decoration: Decoration.Bold),
                    RemainingStyle = new Style(Color.DarkSlateGray1),
                    Width = 40,
                },
                new Markup($"[green]{(_totalFiles > 0 ? _completedFiles * 100.0 / _totalFiles : 0):F1}%[/]")
            );

            rows.Add(new Panel(masterTable)
                .Border(BoxBorder.Rounded)
                .BorderColor(Color.Blue)
                .Header("[bold blue]Download Progress[/]")
                .Expand());

            // Sub-progress bars for active downloads
            if (_activeSlots.Count > 0)
            {
                var subTable = new Table()
                    .AddColumn("File").AddColumn("Progress").AddColumn("%")
                    .Border(TableBorder.Simple)
                    .Expand();

                foreach (var (slot, (fileName, progress)) in _activeSlots.OrderBy(x => x.Key))
                {
                    subTable.AddRow(
                        new Markup($"  [dim]{Markup.Escape(fileName)}[/]"),
                        new ProgressBarWidget
                        {
                            Value = progress,
                            MaxValue = 100,
                            CompletedStyle = new Style(Color.Cyan1),
                            RemainingStyle = new Style(Color.Grey),
                        },
                        new Markup($"[dim]{progress:F0}%[/]")
                    );
                }

                rows.Add(subTable);
            }

            return new Rows(rows);
        }
    }
}

// Usage:
public static async Task DownloadFilesAsync(IReadOnlyList<string> files, int maxConcurrent = 5)
{
    var display = new FileDownloadDisplay(files.Count, maxConcurrent);

    await AnsiConsole.Live(display.Build())
        .AutoClear(true)
        .StartAsync(async ctx =>
        {
            var semaphore = new SemaphoreSlim(maxConcurrent);
            var tasks = new List<Task>();

            for (int i = 0; i < files.Count; i++)
            {
                await semaphore.WaitAsync();
                var fileIndex = i;
                var slot = fileIndex % maxConcurrent;

                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        display.SetSlotActive(slot, files[fileIndex]);
                        ctx.UpdateTarget(display.Build());

                        // Simulate download
                        for (int p = 0; p <= 100; p += 5)
                        {
                            display.UpdateSlotProgress(slot, p);
                            ctx.UpdateTarget(display.Build());
                            await Task.Delay(50);
                        }

                        display.CompleteSlot(slot);
                        ctx.UpdateTarget(display.Build());
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                }));
            }

            await Task.WhenAll(tasks);
        });
}
```

## Pattern 4: Status-Like Spinner Inside LiveDisplay

```csharp
// Instead of using the Status class, compose a spinner manually
await AnsiConsole.Live(new Text(""))
    .StartAsync(async ctx =>
    {
        var spinner = Spinner.Known.Dots;
        var spinnerIndex = 0;
        var statusText = "Connecting...";

        using var cts = new CancellationTokenSource();
        var refreshTask = Task.Run(async () =>
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var frame = spinner.Frames[spinnerIndex % spinner.Frames.Count];
                spinnerIndex++;

                ctx.UpdateTarget(new Markup(
                    $"[yellow]{frame}[/] [bold]{Markup.Escape(statusText)}[/]"
                ));

                await Task.Delay(spinner.Interval, cts.Token).ConfigureAwait(false);
            }
        }, cts.Token);

        // Do work
        statusText = "Downloading data...";
        await Task.Delay(2000);
        statusText = "Processing...";
        await Task.Delay(1000);

        cts.Cancel();
        try { await refreshTask; } catch (OperationCanceledException) { }
    });
```

## Pattern 5: Layout-Based Dashboard

```csharp
await AnsiConsole.Live(new Text(""))
    .StartAsync(async ctx =>
    {
        var layout = new Layout("Root")
            .SplitRows(
                new Layout("Header").Size(3),
                new Layout("Body").SplitColumns(
                    new Layout("Left").Ratio(1),
                    new Layout("Right").Ratio(2)
                ),
                new Layout("Footer").Size(3)
            );

        layout["Header"].Update(
            new Panel(new Markup("[bold blue]Dashboard[/]"))
                .Border(BoxBorder.Rounded)
                .Expand());

        layout["Left"].Update(
            new Panel(new Markup("Status: [green]Online[/]"))
                .Header("System"));

        layout["Right"].Update(
            new Panel(new Table()
                .AddColumn("Metric").AddColumn("Value")
                .AddRow("CPU", "45%")
                .AddRow("Memory", "2.1 GB"))
                .Header("Metrics"));

        layout["Footer"].Update(
            new Panel(new Markup("[dim]Press Ctrl+C to exit[/]"))
                .Expand());

        ctx.UpdateTarget(layout);

        // Update loop
        while (!cancellationToken.IsCancellationRequested)
        {
            // Update metrics...
            ctx.Refresh();
            await Task.Delay(1000, cancellationToken);
        }
    });
```

## Anti-Patterns — What NOT To Do

### ❌ Never nest live components
```csharp
// WRONG — will throw InvalidOperationException
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    await AnsiConsole.Progress().StartAsync(async pCtx =>  // BOOM!
    {
        var task = pCtx.AddTask("Download");
    });
});
```

### ❌ Never use prompts during live rendering
```csharp
// WRONG — will throw InvalidOperationException
await AnsiConsole.Progress().StartAsync(async ctx =>
{
    var answer = AnsiConsole.Ask<string>("Continue?");  // BOOM!
});
```

### ❌ Never share mutable widgets across threads without locking
```csharp
// WRONG — Table is NOT thread-safe
var table = new Table().AddColumn("Name");
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    // Multiple threads modifying table without synchronization
    Parallel.For(0, 100, i =>
    {
        table.AddRow($"Item {i}");  // RACE CONDITION!
        ctx.Refresh();
    });
});

// CORRECT — Use lock
var tableLock = new object();
Parallel.For(0, 100, i =>
{
    lock (tableLock)
    {
        table.AddRow($"Item {i}");
        ctx.Refresh();
    }
});
```

### ❌ Never create new ProgressBarWidget instances each refresh
```csharp
// INEFFICIENT — Creates garbage every frame
// Instead, mutate the Value property of existing ProgressBarWidget instances
```
