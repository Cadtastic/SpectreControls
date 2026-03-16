# Console Backend Architecture

## IAnsiConsole Interface

The central interface for all console operations:

```csharp
public interface IAnsiConsole
{
    Profile Profile { get; }           // Terminal capabilities
    IAnsiConsoleCursor Cursor { get; } // Cursor control
    IAnsiConsoleInput Input { get; }   // Keyboard input
    IExclusivityMode ExclusivityMode { get; } // Exclusive operations
    RenderPipeline Pipeline { get; }   // Render hooks

    void Write(IRenderable renderable);
    void WriteAnsi(Action<AnsiWriter> action);
    void Clear(bool home);
}
```

## AnsiConsoleFacade (Internal Implementation)

The primary implementation. Key design points:

```csharp
internal sealed class AnsiConsoleFacade : IAnsiConsole
{
    private readonly Lock _renderLock = LockFactory.Create();
    private readonly IAnsiConsoleBackend _backend;

    public void Write(IRenderable renderable)
    {
        lock (_renderLock)
        {
            // 1. Process through render pipeline (hooks)
            var processedRenderables = Pipeline.Process(options, new[] { renderable });

            // 2. Render each to segments
            foreach (var r in processedRenderables)
            {
                var segments = r.Render(options, maxWidth);
                _backend.Write(segments);
            }
        }
    }
}
```

### Backend Selection
- `AnsiConsoleBackend` — For ANSI-capable terminals (writes escape codes)
- `LegacyConsoleBackend` — Fallback for terminals without ANSI support (uses Console.ForegroundColor etc.)

## Profile

```csharp
public sealed class Profile
{
    public TextWriter Out { get; }
    public Encoding Encoding { get; set; }
    public int Width { get; }
    public int Height { get; }
    public Capabilities Capabilities { get; }
}

public sealed class Capabilities
{
    public ColorSystem? ColorSystem { get; set; }
    public bool Ansi { get; set; }
    public bool Links { get; set; }
    public bool Interactive { get; set; }
    public bool Unicode { get; set; }
}
```

## ExclusivityMode

```csharp
public interface IExclusivityMode
{
    T Run<T>(Func<T> func);
    Task<T> RunAsync<T>(Func<Task<T>> func);
}
```

### DefaultExclusivityMode
```csharp
internal sealed class DefaultExclusivityMode : IExclusivityMode
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public T Run<T>(Func<T> func)
    {
        if (!_semaphore.Wait(0))
        {
            throw new InvalidOperationException(
                "Trying to run one or more interactive functions concurrently.");
        }

        try { return func(); }
        finally { _semaphore.Release(); }
    }
}
```

### NoopExclusivityMode (Testing)
```csharp
// Used by TestConsole — does NOT enforce exclusivity
internal sealed class NoopExclusivityMode : IExclusivityMode
{
    public T Run<T>(Func<T> func) => func();
    public Task<T> RunAsync<T>(Func<Task<T>> func) => func();
}
```

## Console Creation

### Default Static Console
`AnsiConsole.Console` is a lazily-created singleton `IAnsiConsole` that auto-detects terminal capabilities.

### Custom Console
```csharp
var console = AnsiConsole.Create(new AnsiConsoleSettings
{
    Ansi = AnsiSupport.Yes,
    ColorSystem = ColorSystemSupport.TrueColor,
    Interactive = InteractionSupport.No,
    Out = new AnsiConsoleOutput(Console.Out),
    ExclusivityMode = new MyCustomExclusivityMode(),
});
```

### Multiple Console Instances
You CAN create multiple `IAnsiConsole` instances writing to different outputs. Each has its own exclusivity semaphore, so theoretically you could run LiveDisplay on one console and Progress on another — but they would both write to the terminal and cause visual conflicts unless they write to separate streams.

## RenderOptions

```csharp
public readonly struct RenderOptions
{
    public Capabilities Capabilities { get; }
    public int ConsoleWidth { get; }
    public int ConsoleHeight { get; }
    public Justify? Justification { get; }
    // ... other layout context
}
```

Created from the console Profile at render time, passed to `Measure()` and `Render()` methods.
