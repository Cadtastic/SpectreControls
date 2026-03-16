# Progress Display

## Overview
Animated progress bars for tracking task completion. Supports multiple concurrent tasks with customizable columns.

## CRITICAL THREAD SAFETY WARNING
**Progress displays are NOT thread safe. Using them together with other interactive components such as prompts, status displays, live displays, or other progress displays is NOT supported.**

## Basic Usage

```csharp
await AnsiConsole.Progress()
    .StartAsync(async ctx =>
    {
        var task1 = ctx.AddTask("[green]Downloading[/]");
        var task2 = ctx.AddTask("[blue]Processing[/]");

        while (!ctx.IsFinished)
        {
            await Task.Delay(50);
            task1.Increment(1.5);
            task2.Increment(0.8);
        }
    });
```

## API

### Creating Progress
```csharp
AnsiConsole.Progress()
    .AutoClear(false)           // Don't clear on completion (default false)
    .AutoRefresh(true)          // Auto-refresh display (default true)
    .HideCompleted(false)       // Hide completed tasks (default false)
    .Columns(new ProgressColumn[]
    {
        new TaskDescriptionColumn(),
        new ProgressBarColumn(),
        new PercentageColumn(),
        new RemainingTimeColumn(),
        new SpinnerColumn(),
    })
    .StartAsync(async ctx => { ... });
```

### ProgressContext Methods
- `ctx.AddTask(string description, maxValue: double)` — Returns `ProgressTask`
- `ctx.AddTask(string description, autoStart: false)` — Deferred start
- `ctx.IsFinished` — True when all started tasks are complete
- `ctx.Refresh()` — Manual refresh

### ProgressTask Properties and Methods
- `task.Increment(double value)` — Relative progress
- `task.Value = double` — Absolute value (0 to MaxValue)
- `task.MaxValue` — Maximum value (default 100)
- `task.IsIndeterminate = bool` — Toggle unknown-duration mode
- `task.Description = string` — Update description at runtime
- `task.StartTask()` — Start a deferred task
- `task.StopTask()` — Stop the task
- `task.IsStarted` — Whether task has started
- `task.IsFinished` — Whether Value >= MaxValue
- `task.Percentage` — Completion percentage
- `task.Speed` — Current speed (units/second)
- `task.ElapsedTime` — Time elapsed since start
- `task.RemainingTime` — Estimated remaining time

### ProgressTask also implements IProgress<double>
Can be used with .NET APIs that accept `IProgress<T>`:
```csharp
var task = ctx.AddTask("Downloading");
await httpClient.DownloadAsync(url, task); // If API accepts IProgress<double>
```

## Display Columns

| Column | Description |
|--------|-------------|
| `TaskDescriptionColumn` | Task name/description |
| `ProgressBarColumn` | Visual progress bar |
| `PercentageColumn` | Completion percentage |
| `RemainingTimeColumn` | Estimated time remaining |
| `ElapsedTimeColumn` | Elapsed duration |
| `SpinnerColumn` | Animated spinner |
| `DownloadedColumn` | Downloaded bytes display |
| `TransferSpeedColumn` | Transfer rate display |

### ProgressBarColumn Styling
```csharp
new ProgressBarColumn
{
    CompletedStyle = new Style(Color.Green),
    FinishedStyle = new Style(Color.Green, decoration: Decoration.Bold),
    RemainingStyle = new Style(Color.Grey),
    IndeterminateStyle = new Style(Color.Yellow),
    Width = 40,
}
```

## Configuration Properties
- `AutoClear` (bool, default false) — Clear display on completion
- `AutoRefresh` (bool, default true) — Auto-refresh at RefreshRate
- `HideCompleted` (bool, default false) — Hide completed tasks
- `RefreshRate` (TimeSpan, default 100ms = 10Hz)

## Internal Architecture

### How Progress Works
1. Calls `_console.RunExclusive(...)` — Acquires exclusivity semaphore
2. Creates a `ProgressRenderer` (DefaultProgressRenderer or FallbackProgressRenderer)
3. Calls `renderer.Started()` — Hides cursor
4. Attaches renderer to pipeline via `RenderHookScope`
5. Creates `ProgressContext`
6. If `AutoRefresh`, starts `ProgressRefreshThread` (background thread, 100ms interval)
7. Executes user callback
8. Calls `renderer.Completed(AutoClear)`

### ProgressRefreshThread (internal)
Background thread that calls `context.Refresh()` at the configured `RefreshRate`. Uses two `ManualResetEvent` objects for clean shutdown.

### DefaultProgressRenderer (internal, sealed)
The `Update()` method:
1. Acquires lock
2. Calculates delta time
3. Builds a `Grid` with columns matching ProgressColumn list
4. For each visible task, renders each column via `column.Render(options, task, delta)`
5. Sets result on internal `LiveRenderable`

### Thread Safety in Progress
- `ProgressContext._taskLock` — Protects task list (add/remove)
- `ProgressTask` internal lock — Protects value/sample state
- `ProgressTaskState._lock` — Protects key-value dictionary
- `SpinnerColumn` lock — Protects spinner property and width cache

### Custom ProgressColumn
```csharp
public class MyColumn : ProgressColumn
{
    protected override IRenderable Render(
        RenderOptions options,
        ProgressTask task,
        TimeSpan deltaTime)
    {
        return new Markup($"[green]{task.Percentage:F1}%[/]");
    }

    public override int? GetColumnWidth(RenderOptions options)
    {
        return 10; // Fixed width, or null for auto
    }
}
```

## Concurrent Tasks Pattern
```csharp
await AnsiConsole.Progress()
    .StartAsync(async ctx =>
    {
        var tasks = new List<(ProgressTask task, string url)>();
        foreach (var url in urls)
        {
            tasks.Add((ctx.AddTask($"[blue]{url}[/]"), url));
        }

        await Parallel.ForEachAsync(tasks,
            new ParallelOptions { MaxDegreeOfParallelism = 5 },
            async (item, ct) =>
            {
                await DownloadFile(item.url, item.task);
            });
    });
```
