# Type Safety and Thread Safety Pitfalls

## Common Mistakes and How to Avoid Them

### Pitfall 1: Nesting Live Components
**Symptom**: `InvalidOperationException: Trying to run one or more interactive functions concurrently`

```csharp
// ❌ WRONG
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    await AnsiConsole.Progress().StartAsync(async pCtx => { });  // THROWS!
});

// ❌ WRONG
await AnsiConsole.Status().StartAsync("Working", async ctx =>
{
    await AnsiConsole.Progress().StartAsync(async pCtx => { });  // THROWS!
});

// ✅ CORRECT — Use a custom ProgressBarWidget (ProgressBar is internal sealed)
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    var bar = new ProgressBarWidget { Value = 50, MaxValue = 100 };
    table.AddRow(new Markup("Task"), bar);
    ctx.Refresh();
});
```

### Pitfall 2: Unsynchronized Widget Mutation
**Symptom**: Garbled output, IndexOutOfRangeException, missing rows

```csharp
// ❌ WRONG — Table is not thread-safe
var table = new Table().AddColumn("Name");
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    var tasks = Enumerable.Range(0, 10).Select(i =>
        Task.Run(() =>
        {
            table.AddRow($"Item {i}");  // RACE CONDITION!
            ctx.Refresh();
        }));
    await Task.WhenAll(tasks);
});

// ✅ CORRECT — Lock around mutations
var tableLock = new Lock();
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    var tasks = Enumerable.Range(0, 10).Select(i =>
        Task.Run(() =>
        {
            lock (tableLock)
            {
                table.AddRow($"Item {i}");
                ctx.Refresh();
            }
        }));
    await Task.WhenAll(tasks);
});

// ✅ ALSO CORRECT — Rebuild renderable tree each frame
await AnsiConsole.Live(new Text("")).StartAsync(async ctx =>
{
    var items = new ConcurrentBag<string>();
    var tasks = Enumerable.Range(0, 10).Select(i =>
        Task.Run(() =>
        {
            items.Add($"Item {i}");
            // Build new table from current state
            var newTable = new Table().AddColumn("Name");
            foreach (var item in items.ToArray())
                newTable.AddRow(item);
            ctx.UpdateTarget(newTable);
        }));
    await Task.WhenAll(tasks);
});
```

### Pitfall 3: Markup Injection
**Symptom**: `InvalidOperationException` from markup parsing, or unexpected formatting

```csharp
// ❌ WRONG — User input may contain brackets
var input = GetUserInput(); // Could be "Price is [100]"
AnsiConsole.MarkupLine($"[green]{input}[/]");  // CRASH: "[100]" is invalid markup

// ✅ CORRECT — Escape user input
AnsiConsole.MarkupLineInterpolated($"[green]{input}[/]");

// ✅ ALSO CORRECT
AnsiConsole.MarkupLine($"[green]{Markup.Escape(input)}[/]");
```

### Pitfall 4: Using Static AnsiConsole in Libraries
**Symptom**: Cannot test, cannot redirect output

```csharp
// ❌ WRONG — Hard dependency on static console
public class MyService
{
    public void Report()
    {
        AnsiConsole.MarkupLine("[green]Done![/]");
    }
}

// ✅ CORRECT — Accept IAnsiConsole
public class MyService
{
    private readonly IAnsiConsole _console;

    public MyService(IAnsiConsole console)
    {
        _console = console;
    }

    public void Report()
    {
        _console.MarkupLine("[green]Done![/]");
    }
}
```

### Pitfall 5: Blocking the Render Thread
**Symptom**: Frozen display, no spinner animation

```csharp
// ❌ WRONG — Blocking call inside status
await AnsiConsole.Status().StartAsync("Working", async ctx =>
{
    Thread.Sleep(5000);  // Blocks the thread, spinner doesn't animate
});

// ✅ CORRECT — Use async
await AnsiConsole.Status().StartAsync("Working", async ctx =>
{
    await Task.Delay(5000);  // Non-blocking, spinner animates
});
```

### Pitfall 6: Forgetting to Refresh
**Symptom**: Changes don't appear until next auto-refresh (up to 100ms delay)

```csharp
// Slightly wrong — relies on auto-refresh timing
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    table.AddRow("New row");
    // ... display may not update for up to 100ms
});

// ✅ CORRECT — Explicit refresh after mutations
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    table.AddRow("New row");
    ctx.Refresh();  // Immediate update
});
```

### Pitfall 7: Creating Too Many Renderables Per Frame
**Symptom**: High GC pressure, stuttering display

```csharp
// ❌ Inefficient — Creates new objects every 50ms
while (running)
{
    ctx.UpdateTarget(new Panel(
        new Table()
            .AddColumn(new TableColumn("A"))
            .AddColumn(new TableColumn("B"))
            .AddRow(new Markup($"[green]{value}[/]"),
                    new ProgressBarWidget { Value = pct })
    ));
    await Task.Delay(50);
}

// ✅ Better — Reuse mutable widgets, only update values
var bar = new ProgressBarWidget { MaxValue = 100 };
var table = new Table().AddColumn("Label").AddColumn("Progress");
table.AddRow(new Markup("[green]Task[/]"), bar);
var panel = new Panel(table);

while (running)
{
    lock (renderLock)
    {
        bar.Value = pct;
        ctx.Refresh();  // Re-renders existing tree
    }
    await Task.Delay(50);
}
```

### Pitfall 8: Ignoring Terminal Capabilities
**Symptom**: Broken rendering on basic terminals

```csharp
// ❌ WRONG — Assumes Unicode support
yield return new Segment("██████░░░░", style);

// ✅ CORRECT — Check capabilities
protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
{
    if (options.Capabilities.Unicode)
    {
        yield return new Segment("██████░░░░", style);
    }
    else
    {
        yield return new Segment("[####------]", style);
    }
}
```

### Pitfall 9: ProgressTask Thread Safety Misconception
**Symptom**: Unexpected behavior when sharing tasks

```csharp
// ProgressTask.Increment() IS thread-safe (has internal locking)
// But the Progress CONTEXT is protected by exclusivity mode

// ✅ Safe — Multiple threads updating different tasks
await AnsiConsole.Progress().StartAsync(async ctx =>
{
    var task1 = ctx.AddTask("Download A");
    var task2 = ctx.AddTask("Download B");

    await Task.WhenAll(
        Task.Run(() => { for (int i = 0; i < 100; i++) task1.Increment(1); }),
        Task.Run(() => { for (int i = 0; i < 100; i++) task2.Increment(1); })
    );
});

// ✅ Safe — Adding tasks from different threads
await AnsiConsole.Progress().StartAsync(async ctx =>
{
    // ProgressContext.AddTask() uses _taskLock internally
    var tasks = await Task.WhenAll(
        Task.Run(() => ctx.AddTask("Task A")),
        Task.Run(() => ctx.AddTask("Task B"))
    );
});
```

### Pitfall 10: AnsiWriter Lifecycle
**Symptom**: Performance degradation

```csharp
// ❌ WRONG — Creating AnsiWriter is expensive
for (int i = 0; i < 1000; i++)
{
    var writer = new AnsiWriter(Console.Out);  // EXPENSIVE!
    writer.Foreground(Color.Green).Write($"Item {i}").ResetStyle().WriteLine();
}

// ✅ CORRECT — Cache and reuse
var writer = new AnsiWriter(Console.Out);
for (int i = 0; i < 1000; i++)
{
    writer.Foreground(Color.Green).Write($"Item {i}").ResetStyle().WriteLine();
}
```

## Summary: Thread Safety Decision Matrix

| Scenario | Safe? | Solution |
|----------|-------|----------|
| Multiple threads → one ProgressTask | ✅ | ProgressTask has internal locking |
| Multiple threads → different ProgressTasks | ✅ | Each task has own lock |
| Multiple threads → Table.AddRow() | ❌ | Lock externally or rebuild |
| Multiple threads → ctx.Refresh() | ✅ | Uses internal lock + ControlCode |
| Multiple threads → ctx.UpdateTarget() | ✅ | Uses internal lock |
| Progress inside LiveDisplay | ❌ | Use custom ProgressBarWidget (ProgressBar is internal) |
| Status inside LiveDisplay | ❌ | Build spinner manually |
| Prompt during any live component | ❌ | Collect input before starting |
| Two LiveDisplay instances | ❌ | Use one with Layout |
