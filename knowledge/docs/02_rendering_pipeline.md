# Rendering Pipeline

## The IRenderable Interface
Every visual element implements `IRenderable` with two methods:

```csharp
public interface IRenderable
{
    Measurement Measure(RenderOptions options, int maxWidth);
    IEnumerable<Segment> Render(RenderOptions options, int maxWidth);
}
```

### Measure Phase
Returns a `Measurement` with minimum and maximum width constraints without producing output. This allows the layout system to determine how to allocate space.

### Render Phase
Produces `IEnumerable<Segment>` — styled text units that are the atomic rendering currency.

## Segment
An immutable value object representing:
- A piece of styled text
- A line break
- Whitespace
- A control code

```csharp
new Segment(string text, Style style)
```

## Rendering Flow
When `AnsiConsole.Write(renderable)` is called:
1. Acquire render lock (thread safety)
2. Create `RenderOptions` from profile
3. Call `renderable.Render(options, maxWidth)`
4. Collect `Segment[]` output
5. Convert segments to ANSI escape codes
6. Write to `TextWriter` and flush

## The Renderable Base Class
Abstract base class implementing `IRenderable` explicitly, exposing `protected virtual/abstract` methods for subclasses. Custom controls typically extend `Renderable`.

## JustInTimeRenderable
An optimization base class that caches the inner `IRenderable` and only rebuilds when marked dirty:
- Call `MarkAsDirty()` to invalidate cache
- Override `HasDirtyChildren()` for child-driven invalidation
- Used by live components for efficient re-rendering

## RenderPipeline
Manages an ordered list of `IRenderHook` implementations:
- Thread-safe: all `Attach`, `Detach`, and `Process` operations are protected by a lock
- Hooks are processed in **reverse order** (last attached = first processed)

## IRenderHook
```csharp
IEnumerable<IRenderable> Process(RenderOptions options, IEnumerable<IRenderable> renderables)
```
Hooks intercept, wrap, reorder, or replace renderables before they reach the console. Both `LiveDisplayRenderer` and `ProgressRenderer` implement this interface.

## RenderHookScope
An `IDisposable` that attaches a hook on construction and detaches on disposal. Used by `LiveDisplay` and `Progress` to temporarily inject their renderers into the pipeline.

## Custom Renderables
Implement `IRenderable` directly or extend `Renderable`:

```csharp
public class MyWidget : Renderable
{
    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        return new Measurement(4, maxWidth);
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        yield return new Segment("Hello", new Style(Color.Green));
        yield return Segment.LineBreak;
    }
}
```

### Container Pattern
Accept `IRenderable` children, delegate `Measure` and `Render` to them:

```csharp
public class MyContainer : Renderable
{
    private readonly IRenderable _child;

    public MyContainer(IRenderable child)
    {
        _child = child;
    }

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        return _child.Measure(options, maxWidth);
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        return _child.Render(options, maxWidth);
    }
}
```

## Key Types for Custom Controls
- `Segment(string text, Style style)` — Atomic styled text
- `Segment.LineBreak` — Line break segment
- `RenderOptions.Capabilities.Unicode` — Check terminal capability
- `Style(Color foreground, Color? background, Decoration? decoration)` — Styling
- `Measurement(int min, int max)` — Width constraints
