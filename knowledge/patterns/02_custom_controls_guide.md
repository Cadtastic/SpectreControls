# Building Custom Controls with Spectre.Console

## Architecture Overview

Custom controls fall into three categories:
1. **Static Renderables** — Implement `IRenderable`, render once
2. **Live Controls** — Use `LiveDisplay` internally, update over time
3. **Composite Controls** — Combine multiple Spectre widgets safely

## Category 1: Static Renderables

### Implementing IRenderable Directly
```csharp
public class StatusBadge : IRenderable
{
    public string Label { get; set; }
    public bool IsActive { get; set; }

    public Measurement Measure(RenderOptions options, int maxWidth)
    {
        var text = $"● {Label}";
        return new Measurement(text.Length, text.Length);
    }

    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var color = IsActive ? Color.Green : Color.Red;
        yield return new Segment("● ", new Style(color));
        yield return new Segment(Label, Style.Plain);
    }
}
```

### Extending Renderable Base Class
```csharp
public class PercentageBar : Renderable
{
    public double Value { get; set; }
    public double MaxValue { get; set; } = 100;
    public int Width { get; set; } = 20;
    public Style FilledStyle { get; set; } = new(Color.Green);
    public Style EmptyStyle { get; set; } = new(Color.Grey);

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        return new Measurement(Width, Width);
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var effectiveWidth = Math.Min(Width, maxWidth);
        var pct = MaxValue > 0 ? Value / MaxValue : 0;
        var filled = (int)(effectiveWidth * Math.Clamp(pct, 0, 1));
        var empty = effectiveWidth - filled;

        if (filled > 0)
            yield return new Segment(new string('█', filled), FilledStyle);
        if (empty > 0)
            yield return new Segment(new string('░', empty), EmptyStyle);
    }
}
```

## Category 2: Live Controls

### Thread-Safe Live Control Template
```csharp
public class MyLiveControl<TState> where TState : class
{
    private readonly IAnsiConsole _console;
    private readonly Lock _stateLock = new();
    private TState _state;

    public MyLiveControl(IAnsiConsole console, TState initialState)
    {
        _console = console;
        _state = initialState;
    }

    public async Task<TResult> RunAsync<TResult>(
        Func<IMyLiveContext<TState>, Task<TResult>> action,
        CancellationToken ct = default)
    {
        return await _console.Live(BuildRenderable())
            .AutoClear(false)
            .StartAsync(async ctx =>
            {
                var liveCtx = new MyLiveContext<TState>(this, ctx);

                // Optional: auto-refresh
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var refreshTask = AutoRefreshAsync(ctx, cts.Token);

                try
                {
                    return await action(liveCtx);
                }
                finally
                {
                    cts.Cancel();
                    try { await refreshTask; } catch (OperationCanceledException) { }
                }
            });
    }

    internal void UpdateState(Action<TState> updater)
    {
        lock (_stateLock)
        {
            updater(_state);
        }
    }

    internal IRenderable BuildRenderable()
    {
        lock (_stateLock)
        {
            return BuildFromState(_state); // Override in derived class
        }
    }

    protected virtual IRenderable BuildFromState(TState state)
    {
        throw new NotImplementedException("Override in derived class");
    }

    private async Task AutoRefreshAsync(LiveDisplayContext ctx, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            ctx.UpdateTarget(BuildRenderable());
            await Task.Delay(100, ct);
        }
    }
}
```

### Key Rules for Live Controls
1. **One LiveDisplay per control** — Never nest
2. **Lock all shared state** — Mutable widgets are NOT thread-safe
3. **Build new IRenderable trees on refresh** — Or lock when mutating existing ones
4. **Use ctx.UpdateTarget() for full rebuilds** — Safest approach
5. **Use ctx.Refresh() for mutable widget updates** — Requires external locking

## Category 3: Composite Controls

### Safely Embedding Widgets
```csharp
public class StatusPanel : Renderable
{
    private readonly string _title;
    private readonly List<(string Label, IRenderable Widget)> _items = new();

    public StatusPanel(string title) => _title = title;

    public StatusPanel AddItem(string label, IRenderable widget)
    {
        _items.Add((label, widget));
        return this;
    }

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        // Panel adds border overhead
        var innerMax = maxWidth - 4; // 2 chars border each side
        var childMeasurements = _items
            .Select(i => i.Widget.Measure(options, innerMax));

        var min = childMeasurements.Max(m => m.Min) + 4;
        return new Measurement(min, maxWidth);
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var grid = new Grid();
        grid.AddColumn(); // Label
        grid.AddColumn(); // Widget

        foreach (var (label, widget) in _items)
        {
            grid.AddRow(new Markup($"[bold]{Markup.Escape(label)}[/]"), widget);
        }

        var panel = new Panel(grid)
            .Header($"[bold]{Markup.Escape(_title)}[/]")
            .Border(BoxBorder.Rounded)
            .Expand();

        // Delegate to Panel's Render
        return ((IRenderable)panel).Render(options, maxWidth);
    }
}
```

## Type Safety Considerations

### The IRenderable Contract
- `Measure()` MUST be pure — no side effects, no state changes
- `Render()` SHOULD be pure — return segments based on current state
- Both can be called multiple times per frame
- Both can be called from the render lock thread

### Mutable vs Immutable Renderables
**Mutable** (Table, Grid, Tree): Can be modified after creation. Require locking if accessed from multiple threads.

**Effectively Immutable** (Markup, Text, Panel wrapping string): Thread-safe to read from multiple threads. Unsafe to modify.

**Recommendation**: For live controls, prefer building NEW renderable trees each refresh rather than mutating existing ones. This avoids race conditions.

### ProgressBar Widget Type Safety
The `Spectre.Console.ProgressBar` class is `internal sealed` — it is **not accessible** outside the
Spectre.Console assembly. You cannot use `new ProgressBar { ... }` in your own code.

To get a standalone progress bar `IRenderable`, create a custom replacement (e.g., `ProgressBarWidget`):
```csharp
public sealed class ProgressBarWidget : Renderable
{
    public double Value { get; set; }
    public double MaxValue { get; set; } = 100;
    public int? Width { get; set; }
    public Style CompletedStyle { get; set; } = new(Color.Green);
    public Style FinishedStyle { get; set; } = new(Color.Green);
    public Style RemainingStyle { get; set; } = new(Color.Grey);

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        var w = Width ?? maxWidth;
        return new Measurement(w, w);
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var effectiveWidth = Math.Min(Width ?? maxWidth, maxWidth);
        var pct = MaxValue > 0 ? Math.Clamp(Value / MaxValue, 0, 1) : 0;
        var filled = (int)(effectiveWidth * pct);
        var empty = effectiveWidth - filled;
        var isFinished = Value >= MaxValue;

        if (filled > 0)
            yield return new Segment(new string('━', filled),
                isFinished ? FinishedStyle : CompletedStyle);
        if (empty > 0)
            yield return new Segment(new string('━', empty), RemainingStyle);
    }
}
```

This custom widget is NOT thread-safe. If multiple threads write to `Value` while the render thread reads it, you need locking:
```csharp
// Safe pattern: create new ProgressBarWidget each frame
// instead of mutating a shared one
lock (_lock)
{
    var bar = new ProgressBarWidget { Value = _currentValue, MaxValue = _maxValue };
    // Use bar in your renderable tree
}
```

## Testing Custom Controls

Use `TestConsole` from `Spectre.Console.Testing`:

```csharp
[Fact]
public void StatusBadge_Renders_Active()
{
    var console = new TestConsole();
    var badge = new StatusBadge { Label = "Server", IsActive = true };
    console.Write(badge);
    Assert.Contains("●", console.Output);
    Assert.Contains("Server", console.Output);
}
```

**Note**: `TestConsole` uses `NoopExclusivityMode` — it won't catch exclusivity violations.
