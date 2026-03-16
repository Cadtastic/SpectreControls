# Live Display

## Overview
LiveDisplay provides real-time updates to console content without scrolling. It uses cursor repositioning (not screen clearing) to prevent flicker.

## CRITICAL THREAD SAFETY WARNING
**Live Display is NOT thread safe. Using it together with other interactive components such as prompts, progress displays, status displays, or other live displays is NOT supported.**

You CANNOT nest or compose live-rendering components. No progress inside live, no prompts inside live, no live display inside another live display.

## API

### Creating a Live Display
```csharp
// With a mutable widget
var table = new Table().AddColumn("Name").AddColumn("Status");

await AnsiConsole.Live(table)
    .StartAsync(async ctx =>
    {
        table.AddRow("Task 1", "[green]Done[/]");
        ctx.Refresh();

        await Task.Delay(1000);

        table.AddRow("Task 2", "[yellow]Running[/]");
        ctx.Refresh();
    });
```

### Start Methods
- `Start(Action<LiveDisplayContext>)` — Synchronous
- `Start<T>(Func<LiveDisplayContext, T>)` — With return value
- `StartAsync(Func<LiveDisplayContext, Task>)` — Async
- `StartAsync<T>(Func<LiveDisplayContext, Task<T>>)` — Async with return

### LiveDisplayContext Methods
- `ctx.Refresh()` — Re-render after modifying mutable widgets
- `ctx.UpdateTarget(IRenderable)` — Replace entire renderable

### Configuration
```csharp
AnsiConsole.Live(table)
    .Overflow(VerticalOverflow.Ellipsis)  // Ellipsis, Crop, Visible
    .Cropping(VerticalOverflowCropping.Top)  // Top, Bottom
    .AutoClear(true)  // Clear display on completion
    .StartAsync(async ctx => { ... });
```

## Internal Architecture

### How LiveDisplay Works
1. `StartAsync` calls `_console.RunExclusive(...)` to acquire the exclusivity semaphore
2. Creates a `LiveDisplayContext` (holds a `LiveRenderable` and a lock)
3. Creates a `LiveDisplayRenderer` (an `IRenderHook`) and calls `Started()` (hides cursor)
4. Attaches the renderer to the pipeline via `RenderHookScope`
5. Executes the user's callback
6. On completion, detaches hook, calls `Completed()` (shows cursor, optionally clears)

### LiveRenderable (internal, sealed)
Manages:
- The current `IRenderable` target (protected by lock)
- `SegmentShape` tracking previous render dimensions for cursor repositioning
- Overflow handling (crop/ellipsis)
- `PositionCursor()` — Returns control code to reposition
- `RestoreCursor()` — Clears previous lines

### LiveDisplayRenderer (internal, sealed, IRenderHook)
The `Process` method:
1. Acquires `_context.Lock`
2. Yields cursor positioning
3. Yields all original renderables (anything else being written)
4. Yields `_context.Live` (the live renderable itself)

This means: during a live display, any `console.Write(...)` gets injected BEFORE the live content, and the live content always re-renders last.

### Refresh Mechanism
`ctx.Refresh()` writes `ControlCode.Empty` to trigger the render pipeline, which causes the `LiveDisplayRenderer` to re-render.

## Patterns for Live Display

### Updating a Table
```csharp
var table = new Table().AddColumn("Task").AddColumn("Status");

await AnsiConsole.Live(table)
    .AutoClear(false)
    .StartAsync(async ctx =>
    {
        for (int i = 0; i < 10; i++)
        {
            table.AddRow($"Task {i}", "[yellow]Processing[/]");
            ctx.Refresh();
            await Task.Delay(500);
            table.UpdateCell(i, 1, new Markup("[green]Complete[/]"));
            ctx.Refresh();
        }
    });
```

### Replacing Entire Content
```csharp
await AnsiConsole.Live(new Markup("Starting..."))
    .StartAsync(async ctx =>
    {
        ctx.UpdateTarget(new Panel("Phase 1"));
        await Task.Delay(1000);

        ctx.UpdateTarget(new Panel("Phase 2"));
        await Task.Delay(1000);

        ctx.UpdateTarget(new Markup("[green]Done![/]"));
    });
```

### Live Layout
```csharp
var layout = new Layout("Root")
    .SplitColumns(
        new Layout("Left"),
        new Layout("Right")
    );

await AnsiConsole.Live(layout)
    .StartAsync(async ctx =>
    {
        layout["Left"].Update(new Panel("Left Content"));
        layout["Right"].Update(new Panel("Right Content"));
        ctx.Refresh();
    });
```
