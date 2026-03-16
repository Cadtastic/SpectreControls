# Render Hook Pipeline — How Live Rendering Works

## Overview
The render hook pipeline is the mechanism that allows LiveDisplay, Progress, and Status to intercept and control console output. Understanding it is essential for building custom live controls.

## RenderPipeline Class

```csharp
// Internal, thread-safe ordered list of IRenderHook
class RenderPipeline
{
    private readonly Lock _lock;
    private readonly List<IRenderHook> _hooks;

    void Attach(IRenderHook hook);    // Add hook (acquires lock)
    void Detach(IRenderHook hook);    // Remove hook (acquires lock)
    IEnumerable<IRenderable> Process(RenderOptions options, IEnumerable<IRenderable> renderables);
}
```

### Processing Order
Hooks are processed in **reverse order** — the last attached hook runs first. This means:
- If LiveDisplay attaches its hook first, then you attach a custom hook, your hook processes renderables BEFORE LiveDisplay's hook sees them.

## IRenderHook Interface

```csharp
public interface IRenderHook
{
    IEnumerable<IRenderable> Process(RenderOptions options, IEnumerable<IRenderable> renderables);
}
```

The hook receives the current set of renderables and returns a (possibly modified) set. Hooks can:
- Pass through renderables unchanged
- Add new renderables (like the live content)
- Remove renderables
- Wrap renderables in other renderables
- Replace renderables entirely

## RenderHookScope

```csharp
// Disposable wrapper that attaches on construction, detaches on disposal
internal class RenderHookScope : IDisposable
{
    public RenderHookScope(IAnsiConsole console, IRenderHook hook);
    public void Dispose(); // Detaches the hook
}
```

Used by LiveDisplay and Progress:
```csharp
using var hookScope = new RenderHookScope(_console, renderer);
// ... hook is active during this scope
// On disposal, hook is automatically detached
```

## How LiveDisplay Uses the Pipeline

### LiveDisplayRenderer.Process()
```
1. Acquire _context.Lock
2. yield _context.Live.PositionCursor()  // Move cursor back to start of live area
3. foreach (var renderable in renderables)
       yield renderable                   // Pass through any other writes
4. yield _context.Live                   // Render the live content LAST
```

### Key Insight: Write Injection
During a live display, any call to `console.Write(something)` triggers the pipeline. The `LiveDisplayRenderer` hook:
1. Repositions the cursor to the start of the live area
2. Injects the "something" BEFORE the live content
3. Re-renders the live content AFTER

This means `console.Write()` acts like "write above the live area" during live rendering.

## How Progress Uses the Pipeline

### DefaultProgressRenderer.Process()
```
1. Acquire _lock
2. yield _live.PositionCursor()          // Same cursor management
3. foreach (var renderable in renderables)
       yield renderable                   // Pass through other writes
4. yield _live                           // Render progress grid LAST
```

Structurally identical to LiveDisplayRenderer.

### DefaultProgressRenderer.Update()
```
1. Acquire _lock
2. Calculate delta time from stopwatch
3. Build a Grid with columns matching ProgressColumn list
4. For each visible task:
       For each column:
           Render column.Render(options, task, delta)
           Add to grid row
5. Apply user's RenderHook function (if any)
6. Set result on internal LiveRenderable
```

## The Refresh Mechanism

### ctx.Refresh() in LiveDisplay
```csharp
public void Refresh()
{
    lock (Lock)
    {
        _console.Write(ControlCode.Empty);
    }
}
```

Writing `ControlCode.Empty` triggers the render pipeline without producing visible output. The pipeline's `Process()` method runs, which causes the renderer hook to re-render the live content.

### ctx.Refresh() in Progress
```csharp
public void Refresh()
{
    _renderer.Update(this);        // Rebuild the progress grid
    _console.Write(ControlCode.Empty);  // Trigger the pipeline
}
```

## Cursor Management

### LiveRenderable
- Tracks `SegmentShape` (height/width of previous render)
- `PositionCursor()` returns a control code that moves cursor UP by the previous height
- `RestoreCursor()` clears the previous lines before repositioning

### Why Nesting Fails at the Pipeline Level
If two render hooks both try to manage cursor position:
1. Hook A positions cursor for its content
2. Hook B positions cursor for its content (OVERWRITES Hook A's positioning)
3. Output is garbled because cursor is in the wrong position

This is why the exclusivity semaphore exists — it's not just about locks, it's about cursor ownership.

## Building Custom Hooks

While `IRenderHook` is public, building custom hooks requires understanding:
1. Cursor positioning is YOUR responsibility
2. You must track the shape of your rendered output
3. You must coordinate with any other hooks in the pipeline
4. The safest approach is to use LiveDisplay and compose everything as `IRenderable` trees

### Safe Custom Hook Pattern
```csharp
public class MyRenderHook : IRenderHook
{
    private readonly LiveRenderable _live;
    private readonly Lock _lock = new();

    public IEnumerable<IRenderable> Process(
        RenderOptions options,
        IEnumerable<IRenderable> renderables)
    {
        lock (_lock)
        {
            yield return _live.PositionCursor();

            foreach (var renderable in renderables)
                yield return renderable;

            yield return _live;
        }
    }
}
```
