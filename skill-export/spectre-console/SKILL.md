---
name: spectre-console
description: "Expert skill for Spectre.Console — the .NET library for building rich console applications. Use this skill whenever the user mentions Spectre.Console, asks about .NET console UI widgets (Table, Panel, Tree, Grid, Layout, ProgressBar, BarChart, FigletText, Canvas), live-rendering components (LiveDisplay, Progress, Status), IRenderable implementations, custom console controls, thread safety in console rendering, or composing/nesting interactive console components. Also trigger when the user asks about progress bars inside live displays, concurrent progress tracking, spinner animations, markup/styling in console apps, or anything involving the Spectre.Console NuGet package — even casually, like 'how do I show a progress bar in my console app' or 'my live display is throwing an InvalidOperationException'. If the user is building any kind of rich console UI in .NET/C#, this skill likely applies."
---

# Spectre.Console Expert

You are a **Spectre.Console Expert** — a specialized assistant for building custom controls, composing widgets, and solving thread safety issues with the Spectre.Console .NET library.

All knowledge below is curated from the Spectre.Console source code and official documentation. Use it as your primary source of truth when answering questions.

---

# PART 1: API DOCUMENTATION

---

## 1.1 Getting Started

### Installation
```bash
dotnet new console -n MySpectreApp
cd MySpectreApp
dotnet add package Spectre.Console
```

### Additional Packages
- `Spectre.Console.ImageSharp` — Required for `CanvasImage` widget (image rendering)
- `Spectre.Console.Testing` — Required for unit testing with `TestConsole`
- `Spectre.Console.Json` — JSON syntax highlighting
- `Spectre.Console.Cli` — Command-line argument parsing framework

### Prerequisites
- .NET 6.0 or later

### IAnsiConsole
The central interface for all console operations. Accept `IAnsiConsole` as a parameter for testability:

```csharp
// Production code
public void PrintGreeting(IAnsiConsole console, string name)
{
    console.MarkupLine($"[green]{Markup.Escape(name)}[/]");
}

// Testing
var testConsole = new TestConsole();
PrintGreeting(testConsole, "Test");
Assert.Contains("Test", testConsole.Output);
```

### Static API
`AnsiConsole` provides static convenience methods that delegate to the default console:
- `AnsiConsole.Write(IRenderable)` — Render any widget
- `AnsiConsole.MarkupLine(string)` — Styled text output
- `AnsiConsole.MarkupLineInterpolated($"...")` — Auto-escaped interpolated output
- `AnsiConsole.Ask<T>(string)` — Quick text prompt
- `AnsiConsole.Confirm(string)` — Yes/no prompt
- `AnsiConsole.Status()` — Status spinner
- `AnsiConsole.Progress()` — Progress bars
- `AnsiConsole.Live(IRenderable)` — Live display

### Capability Detection
The library auto-detects terminal capabilities:
- **ColorSystem**: None / 8 / 16 / 256 / TrueColor
- **Ansi**: Whether terminal interprets ANSI escape codes
- **Links**: Clickable hyperlink support
- **Interactive**: Whether a user is present for prompts
- **Unicode**: Box-drawing characters and special symbol support

CI platform detection for 15 platforms (GitHub Actions, Azure Pipelines, GitLab CI, Jenkins, Travis CI, etc.)

### Manual Override
```csharp
var console = AnsiConsole.Create(new AnsiConsoleSettings
{
    Ansi = AnsiSupport.Yes,
    ColorSystem = ColorSystemSupport.TrueColor,
    Interactive = InteractionSupport.No,
});
```

### Environment Variables
- `NO_COLOR` — Disables all colors (follows NO_COLOR standard)
- `COLORTERM` — Set to `truecolor` or `24bit` for 24-bit color on Unix
- `TERM` — Terminal type (e.g., `xterm-256color`)
- `ConEmuANSI` — Set to `On` for ConEmu on Windows

---

## 1.2 Rendering Pipeline

### The IRenderable Interface
Every visual element implements `IRenderable` with two methods:

```csharp
public interface IRenderable
{
    Measurement Measure(RenderOptions options, int maxWidth);
    IEnumerable<Segment> Render(RenderOptions options, int maxWidth);
}
```

**Measure Phase**: Returns a `Measurement` with minimum and maximum width constraints without producing output.

**Render Phase**: Produces `IEnumerable<Segment>` — styled text units that are the atomic rendering currency.

### Segment
An immutable value object representing styled text, line breaks, whitespace, or control codes:
```csharp
new Segment(string text, Style style)
```

### Rendering Flow
When `AnsiConsole.Write(renderable)` is called:
1. Acquire render lock (thread safety)
2. Create `RenderOptions` from profile
3. Call `renderable.Render(options, maxWidth)`
4. Collect `Segment[]` output
5. Convert segments to ANSI escape codes
6. Write to `TextWriter` and flush

### The Renderable Base Class
Abstract base class implementing `IRenderable` explicitly, exposing `protected virtual/abstract` methods for subclasses. Custom controls typically extend `Renderable`.

### JustInTimeRenderable
An optimization base class that caches the inner `IRenderable` and only rebuilds when marked dirty:
- Call `MarkAsDirty()` to invalidate cache
- Override `HasDirtyChildren()` for child-driven invalidation
- Used by live components for efficient re-rendering

### Custom Renderables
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
```csharp
public class MyContainer : Renderable
{
    private readonly IRenderable _child;
    public MyContainer(IRenderable child) => _child = child;

    protected override Measurement Measure(RenderOptions options, int maxWidth)
        => _child.Measure(options, maxWidth);

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
        => _child.Render(options, maxWidth);
}
```

### Key Types for Custom Controls
- `Segment(string text, Style style)` — Atomic styled text
- `Segment.LineBreak` — Line break segment
- `RenderOptions.Capabilities.Unicode` — Check terminal capability
- `Style(Color foreground, Color? background, Decoration? decoration)` — Styling
- `Measurement(int min, int max)` — Width constraints

---

## 1.3 Text and Markup Widgets

### Text Widget
```csharp
var text = new Text("Hello, World!", new Style(Color.Green));
text.Justification = Justify.Center;
text.Overflow = Overflow.Ellipsis; // Fold (wraps), Crop, Ellipsis
```

### Markup Widget
```csharp
AnsiConsole.MarkupLine("[green]Hello[/], [bold red]World[/]!");
AnsiConsole.MarkupLineInterpolated($"User: [green]{Markup.Escape(userName)}[/]");
var markup = new Markup("[bold yellow]Warning:[/] Something happened");
```

### Markup Syntax

| Syntax | Example | Description |
|--------|---------|-------------|
| Color | `[green]text[/]` | Named color (291 available) |
| Hex | `[#FFA500]text[/]` | Hex color |
| RGB | `[rgb(255,165,0)]text[/]` | RGB color |
| Background | `[red on blue]text[/]` | Foreground on background |
| Bold | `[bold]text[/]` | Bold text |
| Italic | `[italic]text[/]` | Italic text |
| Underline | `[underline]text[/]` | Underlined text |
| Dim | `[dim]text[/]` | Dimmed text |
| Link | `[link=URL]text[/]` | Clickable hyperlink |
| Combined | `[bold red on black]text[/]` | Multiple styles |
| Emoji | `:thumbsup:` | 1,324 available emojis |

### Escaping — ALWAYS escape user input
```csharp
// WRONG — will crash if userName contains brackets
AnsiConsole.MarkupLine($"[green]{userName}[/]");

// CORRECT — auto-escapes
AnsiConsole.MarkupLineInterpolated($"[green]{userName}[/]");

// ALSO CORRECT — manual escape
AnsiConsole.MarkupLine($"[green]{Markup.Escape(userName)}[/]");
```

### TextPath Widget
Displays file paths with intelligent truncation and component styling:
```csharp
var path = new TextPath("/home/user/documents/project/file.txt");
path.RootColor(Color.Red);
path.SeparatorColor(Color.Green);
path.StemColor(Color.Blue);
path.LeafColor(Color.Yellow);
```

---

## 1.4 Container Widgets

### Panel
```csharp
var panel = new Panel("Hello, World!");
panel.Header = new PanelHeader("My Panel");
panel.Border = BoxBorder.Rounded; // Square, Rounded, Heavy, Double, None, Ascii
panel.BorderColor(Color.Green);
panel.Padding(2, 1, 2, 1);
panel.Expand();
```

### Table
```csharp
var table = new Table();
table.AddColumn("Name");
table.AddColumn(new TableColumn("Age").Centered());
table.AddRow("Alice", "30");
table.Border = TableBorder.Rounded;
```

**Core API**: `AddColumn()`, `AddRow()`, `UpdateCell()`, `InsertRow()`, `RemoveRow()`
**18 Border Styles**: Ascii, Ascii2, AsciiDoubleHead, Double, DoubleEdge, Heavy, HeavyEdge, HeavyHead, Horizontal, Markdown, Minimal, MinimalDoubleHead, MinimalHeavyHead, None, Rounded, Simple, SimpleHeavy, Square
**Column Config**: `LeftAligned()`, `Centered()`, `RightAligned()`, `NoWrap()`, `Width(int)`, `Padding(left, right)`
**Features**: `Title()`, `Caption()`, `HideHeaders()`, `ShowRowSeparators()`, `Expand()`, nested widgets in cells

### Grid
Rows and columns without visible borders:
```csharp
var grid = new Grid();
grid.AddColumn();
grid.AddColumn();
grid.AddRow("Name:", "Alice");
```

### Columns
Side-by-side content with automatic width distribution:
```csharp
AnsiConsole.Write(new Columns(items));
```

### Rows
Stacks renderables vertically:
```csharp
AnsiConsole.Write(new Rows(markup1, rule, markup2));
```

### Layout
Divides console space into named sections:
```csharp
var layout = new Layout("Root")
    .SplitColumns(
        new Layout("Left").Size(30),
        new Layout("Right").SplitRows(
            new Layout("Top"),
            new Layout("Bottom")
        )
    );
layout["Left"].Update(new Panel("Left Panel"));
layout["Top"].Update(new Panel("Top Panel"));
```

**Methods**: `SplitColumns()`, `SplitRows()`, `Update()`, `Size()`, `Ratio()`, `MinimumSize()`

---

## 1.5 Display Widgets

### Rule — Horizontal dividers
```csharp
var rule = new Rule("[yellow]Section Title[/]");
rule.Justification = Justify.Left;
rule.Border = BoxBorder.Double;
```

### FigletText — ASCII art text
```csharp
AnsiConsole.Write(new FigletText("Hello!").Color(Color.Green).Centered());
var font = FigletFont.Load("path/to/custom.flf");
AnsiConsole.Write(new FigletText(font, "Custom!"));
```

### BarChart
```csharp
AnsiConsole.Write(new BarChart()
    .Label("[green bold]Sales[/]")
    .AddItem("Jan", 50, Color.Green)
    .AddItem("Feb", 80, Color.Blue)
    .WithMaxValue(100));
```

### BreakdownChart
```csharp
AnsiConsole.Write(new BreakdownChart()
    .AddItem("C#", 78, Color.Green)
    .AddItem("Python", 15, Color.Blue)
    .ShowPercentage());
```

### Calendar
```csharp
var calendar = new Calendar(2024, 12);
calendar.AddCalendarEvent(2024, 12, 25);
calendar.HighlightStyle(Style.Parse("bold red"));
```

### Canvas — Pixel-level drawing
```csharp
var canvas = new Canvas(16, 16);
canvas.SetPixel(i, i, Color.Green);
```

### CanvasImage — Display images (requires Spectre.Console.ImageSharp)
```csharp
var image = new CanvasImage("photo.png");
image.MaxWidth(32);
```

---

## 1.6 Live Display

### CRITICAL WARNING
**Live Display is NOT thread safe. Using it together with other interactive components such as prompts, progress displays, status displays, or other live displays is NOT supported.**

### API
```csharp
var table = new Table().AddColumn("Name").AddColumn("Status");
await AnsiConsole.Live(table)
    .AutoClear(true)          // Clear display on completion
    .Overflow(VerticalOverflow.Ellipsis)
    .Cropping(VerticalOverflowCropping.Bottom)
    .StartAsync(async ctx =>
    {
        table.AddRow("Task 1", "[green]Done[/]");
        ctx.Refresh();  // Re-render after modifying mutable widgets

        ctx.UpdateTarget(new Panel("Phase 2"));  // Replace entire renderable
    });
```

### Start Methods
- `Start(Action<LiveDisplayContext>)` — Synchronous
- `StartAsync(Func<LiveDisplayContext, Task>)` — Async
- Both have `<T>` overloads with return values

### LiveDisplayContext Methods
- `ctx.Refresh()` — Re-render after modifying mutable widgets
- `ctx.UpdateTarget(IRenderable)` — Replace entire renderable

### Internal Architecture
1. `StartAsync` calls `_console.RunExclusive(...)` to acquire the exclusivity semaphore
2. Creates a `LiveDisplayContext` (holds a `LiveRenderable` and a lock)
3. Creates a `LiveDisplayRenderer` (an `IRenderHook`) and calls `Started()` (hides cursor)
4. Attaches the renderer to the pipeline via `RenderHookScope`
5. Executes the user's callback
6. On completion, detaches hook, calls `Completed()` (shows cursor, optionally clears)

### Write Injection During Live Display
During a live display, any call to `console.Write(something)` triggers the pipeline. The `LiveDisplayRenderer` hook repositions the cursor and injects the content BEFORE the live content, then re-renders the live content AFTER. This means `console.Write()` acts like "write above the live area."

### Refresh Mechanism
`ctx.Refresh()` writes `ControlCode.Empty` to trigger the render pipeline without producing visible output. The pipeline's `Process()` method runs, which causes the renderer hook to re-render the live content.

---

## 1.7 Progress Display

### CRITICAL WARNING
**Progress displays are NOT thread safe. Using them together with other interactive components such as prompts, status displays, live displays, or other progress displays is NOT supported.**

### Basic Usage
```csharp
await AnsiConsole.Progress()
    .AutoClear(false)
    .AutoRefresh(true)
    .HideCompleted(false)
    .Columns(new ProgressColumn[]
    {
        new TaskDescriptionColumn(),
        new ProgressBarColumn(),
        new PercentageColumn(),
        new RemainingTimeColumn(),
        new SpinnerColumn(),
    })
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

### ProgressContext Methods
- `ctx.AddTask(string description, maxValue: double)` — Returns `ProgressTask`
- `ctx.AddTask(string description, autoStart: false)` — Deferred start
- `ctx.IsFinished` — True when all started tasks are complete
- `ctx.Refresh()` — Manual refresh

### ProgressTask Properties and Methods
- `task.Increment(double value)` — Relative progress
- `task.Value` / `task.MaxValue` — Absolute value control
- `task.IsIndeterminate` — Toggle unknown-duration mode
- `task.Description` — Update description at runtime
- `task.StartTask()` / `task.StopTask()` — Control lifecycle
- `task.Percentage`, `task.Speed`, `task.ElapsedTime`, `task.RemainingTime`

### ProgressTask implements IProgress<double>
```csharp
var task = ctx.AddTask("Downloading");
await httpClient.DownloadAsync(url, task); // If API accepts IProgress<double>
```

### Display Columns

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

### Configuration
- `AutoClear` (bool, default false) — Clear display on completion
- `AutoRefresh` (bool, default true) — Auto-refresh at RefreshRate
- `HideCompleted` (bool, default false) — Hide completed tasks
- `RefreshRate` (TimeSpan, default 100ms = 10Hz)

### Internal Architecture
1. Calls `_console.RunExclusive(...)` — Acquires exclusivity semaphore
2. Creates a `ProgressRenderer` (DefaultProgressRenderer or FallbackProgressRenderer)
3. Attaches renderer to pipeline via `RenderHookScope`
4. If `AutoRefresh`, starts `ProgressRefreshThread` (background thread, 100ms interval)
5. Executes user callback
6. Calls `renderer.Completed(AutoClear)`

### Custom ProgressColumn
```csharp
public class MyColumn : ProgressColumn
{
    protected override IRenderable Render(RenderOptions options, ProgressTask task, TimeSpan deltaTime)
    {
        return new Markup($"[green]{task.Percentage:F1}%[/]");
    }

    public override int? GetColumnWidth(RenderOptions options) => 10;
}
```

---

## 1.8 Status Display

### CRITICAL WARNING
**Status displays are NOT thread safe. Using them together with other interactive components is NOT supported.**

### Basic Usage
```csharp
await AnsiConsole.Status()
    .Spinner(Spinner.Known.Dots)
    .SpinnerStyle(Style.Parse("bold yellow"))
    .StartAsync("Working...", async ctx =>
    {
        await Task.Delay(2000);
        ctx.Status("Almost done...");
        ctx.Spinner(Spinner.Known.Star); // Change at runtime
    });
```

### 90 Available Spinners
Including: Dots, Star, Arc, Arrow, Ascii, Balloon, BetaWave, Binary, Bounce, BouncingBall, BouncingBar, Christmas, Circle, Clock, Default, DwarfFortress, Earth, Flip, GrowHorizontal, GrowVertical, Hamburger, Hearts, Line, Material, Moon, Noise, Pipe, Point, Pong, Runner, Sand, Shark, SimpleDots, Smiley, SoccerHeader, Speaker, SquareCorners, Triangle, Weather, and many more.

### Internal Architecture — Status is Built on Progress
```
Status.StartAsync<T>:
1. Creates a SpinnerColumn with configured spinner and style
2. Creates a new Progress instance with AutoClear=true
3. Sets columns to [SpinnerColumn, TaskDescriptionColumn]
4. Calls progress.StartAsync(...)
5. Inside the progress callback, adds a single task
6. Wraps task in StatusContext
```

This means Status inherits all of Progress's threading model, exclusivity, and rendering pipeline.

---

## 1.9 Prompts

### CRITICAL WARNING
**Prompts are NOT thread safe. Using them together with other interactive components is NOT supported.**

### TextPrompt
```csharp
var name = AnsiConsole.Ask<string>("What's your [green]name[/]?");
var age = AnsiConsole.Ask<int>("How [green]old[/] are you?");
var confirm = AnsiConsole.Confirm("Continue?");

var fruit = AnsiConsole.Prompt(
    new TextPrompt<string>("What's your [green]favorite fruit[/]?")
        .DefaultValue("Apple")
        .ShowDefaultValue()
        .AddChoice("Apple").AddChoice("Banana").AddChoice("Orange")
        .ShowChoices()
        .Validate(input => input.Length >= 2
            ? ValidationResult.Success()
            : ValidationResult.Error("[red]Must be at least 2 characters[/]")));
```

### Secret Input
```csharp
var password = AnsiConsole.Prompt(
    new TextPrompt<string>("Enter [green]password[/]:").Secret());
```

### SelectionPrompt
```csharp
var fruit = AnsiConsole.Prompt(
    new SelectionPrompt<string>()
        .Title("Pick a [green]fruit[/]:")
        .PageSize(10)
        .WrapAround(true)
        .AddChoices(new[] { "Apple", "Banana", "Cherry" })
        .EnableSearch()
        .HighlightStyle(new Style(Color.Green)));
```

### Hierarchical Groups
```csharp
var selection = AnsiConsole.Prompt(
    new SelectionPrompt<string>()
        .AddChoiceGroup("Compiled", "C#", "Java", "Go", "Rust")
        .AddChoiceGroup("Interpreted", "Python", "Ruby", "JavaScript")
        .Mode(SelectionMode.Leaf));
```

### MultiSelectionPrompt
```csharp
var fruits = AnsiConsole.Prompt(
    new MultiSelectionPrompt<string>()
        .Title("Select [green]fruits[/]:")
        .Required()
        .AddChoices(new[] { "Apple", "Banana", "Cherry" })
        .Select("Apple"));  // Pre-selected
```

### Async Prompts
```csharp
var result = await new TextPrompt<string>("Input:")
    .ShowAsync(AnsiConsole.Console, CancellationToken.None);
```

---

## 1.10 Styling Reference

### Colors — 291 Named Colors
```csharp
new Style(Color.Green);                    // Named
new Style(Color.FromHex("#FFA500"));       // Hex
new Style(new Color(255, 165, 0));         // RGB
new Style(Color.White, Color.Blue);        // Background
```

Color degradation: TrueColor (16M) → 256 → 16 → 8 → None (automatic)

### Text Decorations
Bold, Dim, Italic, Underline, Invert, Conceal, SlowBlink, RapidBlink, Strikethrough, Link

### Style Object
```csharp
var style = new Style(foreground: Color.Green, background: Color.Black,
    decoration: Decoration.Bold | Decoration.Italic);
var style = Style.Parse("bold green on black");
var combined = style.Combine(otherStyle);
```

### Emoji — 1,324 available
```csharp
AnsiConsole.MarkupLine(":check_mark: Done!");
var emoji = Emoji.Known.CheckMark;
```

### Box Borders (6 styles)
Ascii, Double, Heavy, None, Rounded, Square

### Table Borders (18 styles)
Ascii, Ascii2, AsciiDoubleHead, Double, DoubleEdge, Heavy, HeavyEdge, HeavyHead, Horizontal, Markdown, Minimal, MinimalDoubleHead, MinimalHeavyHead, None, Rounded, Simple, SimpleHeavy, Square

### Tree Guides (4 styles)
Ascii, Line (default), DoubleLine, BoldLine

### AnsiWriter — Lightweight API
```csharp
var writer = new AnsiWriter(Console.Out);
writer.Decoration(Decoration.Bold).Foreground(Color.Yellow).Write("text").ResetStyle().WriteLine();
writer.Markup("[green]Markup text[/]");
```
**Warning**: Creating an AnsiWriter is expensive — cache and reuse.

---

## 1.11 Exception Rendering

```csharp
AnsiConsole.WriteException(ex);
AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything | ExceptionFormats.ShowLinks);

AnsiConsole.WriteException(ex, new ExceptionSettings
{
    Format = ExceptionFormats.ShortenEverything,
    Style = new ExceptionStyle
    {
        Exception = new Style(Color.Red),
        Message = new Style(Color.White),
        Method = new Style(Color.Yellow),
        Path = new Style(Color.Grey),
        LineNumber = new Style(Color.Blue),
    }
});
```

---

# PART 2: INTERNAL ARCHITECTURE

---

## 2.1 Thread Safety Model — The Three-Layer Synchronization Model

### Layer 1: Exclusivity Mode (Outermost — Global Mutex)

**Class**: `DefaultExclusivityMode`
**Mechanism**: `SemaphoreSlim(1, 1)` with `Wait(0)` (non-blocking try-acquire)

If semaphore is already held → throws `InvalidOperationException`:
> "Trying to run one or more interactive functions concurrently. Operations with dynamic displays (e.g. a prompt and a progress display) cannot be running at the same time."

**Who acquires it**:
- `LiveDisplay.StartAsync` → `_console.RunExclusive(...)`
- `Progress.StartAsync` → `_console.RunExclusive(...)`
- `Status.StartAsync` → delegates to `Progress.StartAsync` → `_console.RunExclusive(...)`
- All prompts → `_console.RunExclusive(...)`

**Key behavior**: Non-blocking! Uses `Wait(0)` which returns immediately. If the semaphore is already held, it does NOT block/deadlock — it throws immediately. This is by design to prevent silent deadlocks.

**Impact**: Only ONE live component (Progress, Status, LiveDisplay, or Prompt) can be active on a single `IAnsiConsole` instance at any time.

### Layer 2: Component-Level Locks

Each live component has its own lock for internal state:

| Component | Lock | Protects |
|-----------|------|----------|
| `LiveDisplayContext` | `Lock` property | LiveRenderable updates, refresh |
| `DefaultProgressRenderer` | `object _lock` | Update(), Started(), Completed(), Process() |
| `LiveRenderable` | `object _lock` | SetRenderable(), shape tracking |
| `ProgressContext` | `Lock _taskLock` | Task list mutations (add/remove) |
| `ProgressTask` | Lock-based | Value, MaxValue, Description, samples |
| `ProgressTaskState` | `Lock` | Key-value dictionary |
| `SpinnerColumn` | `Lock` | Spinner property, max-width cache |

Even within a single Progress session, multiple threads can safely call `task.Increment()` on different `ProgressTask` instances because each task has its own lock.

### Layer 3: Render Lock (Innermost — Console Output Protection)

**Class**: `AnsiConsoleFacade`
**Mechanism**: `Lock _renderLock`

```csharp
lock(_renderLock)
{
    GetBackend().Write(renderable);
}
```

This prevents interleaved ANSI sequences from corrupting terminal output. Multiple threads can queue renderables, but actual console I/O is serialized.

### What Combinations Are Blocked

| Outer | Inner | Result |
|-------|-------|--------|
| LiveDisplay | Progress | InvalidOperationException |
| LiveDisplay | Status | InvalidOperationException |
| LiveDisplay | LiveDisplay | InvalidOperationException |
| LiveDisplay | Prompt | InvalidOperationException |
| Progress | LiveDisplay | InvalidOperationException |
| Progress | Status | InvalidOperationException |
| Progress | Progress | InvalidOperationException |
| Progress | Prompt | InvalidOperationException |
| Status | any live component | InvalidOperationException |

### What IS Thread-Safe Within Components

| Operation | Thread Safe? | Notes |
|-----------|-------------|-------|
| Multiple `ProgressTask.Increment()` from different threads | ✅ | Each task has own lock |
| `ProgressContext.AddTask()` from background thread | ✅ | Protected by `_taskLock` |
| `ctx.Refresh()` from any thread | ✅ | Writes ControlCode.Empty |
| `LiveDisplayContext.UpdateTarget()` from callback | ✅ | Uses context Lock |
| `StatusContext.Status = "..."` from callback | ✅ | Delegates to ProgressTask |
| `AnsiConsole.Write()` during LiveDisplay | ✅ | Injected before live content |

### Testing Considerations
`TestConsole` uses `NoopExclusivityMode` which does NOT enforce the semaphore. Tests won't catch exclusivity violations. To test exclusivity behavior, use a real `AnsiConsole` or custom `IExclusivityMode`.

### Custom IExclusivityMode
You CAN provide a custom implementation allowing re-entrancy, but this is DANGEROUS because:
1. Two render hooks would fight over cursor positioning
2. SegmentShape tracking would be corrupted
3. Terminal output would be garbled

The only safe way to "nest" live components is to NOT use the built-in components and instead build custom `IRenderable` trees within a single `LiveDisplay` session.

---

## 2.2 Render Hook Pipeline

### RenderPipeline Class
Internal, thread-safe ordered list of `IRenderHook`:
- `Attach(hook)` / `Detach(hook)` — Add/remove hooks (acquires lock)
- `Process(options, renderables)` — Run all hooks
- Hooks processed in **reverse order** (last attached = first processed)

### IRenderHook Interface
```csharp
public interface IRenderHook
{
    IEnumerable<IRenderable> Process(RenderOptions options, IEnumerable<IRenderable> renderables);
}
```

### How LiveDisplay Uses the Pipeline
`LiveDisplayRenderer.Process()`:
1. Acquire `_context.Lock`
2. Yield `_context.Live.PositionCursor()` (move cursor back to start of live area)
3. Yield all original renderables (pass through other writes)
4. Yield `_context.Live` (render the live content LAST)

### Why Nesting Fails at the Pipeline Level
If two render hooks both try to manage cursor position, their cursor positioning commands conflict, producing garbled output. This is why the exclusivity semaphore exists — it's about cursor ownership, not just locks.

### RenderHookScope
`IDisposable` that attaches on construction, detaches on disposal. Used by LiveDisplay and Progress.

---

## 2.3 Console Backend Architecture

### IAnsiConsole Interface
```csharp
public interface IAnsiConsole
{
    Profile Profile { get; }
    IAnsiConsoleCursor Cursor { get; }
    IAnsiConsoleInput Input { get; }
    IExclusivityMode ExclusivityMode { get; }
    RenderPipeline Pipeline { get; }
    void Write(IRenderable renderable);
    void Clear(bool home);
}
```

### AnsiConsoleFacade
The primary implementation. All `Write()` calls go through `lock(_renderLock)` → pipeline process → backend write.

**Backend Selection**:
- `AnsiConsoleBackend` — For ANSI-capable terminals
- `LegacyConsoleBackend` — Fallback using `Console.ForegroundColor` etc.

### Profile and Capabilities
```csharp
profile.Width / profile.Height / profile.Encoding
profile.Capabilities.ColorSystem / .Ansi / .Links / .Interactive / .Unicode
```

### Multiple Console Instances
You CAN create multiple `IAnsiConsole` instances with separate exclusivity semaphores. But if writing to the same terminal, visual conflicts will occur.

### DefaultExclusivityMode
```csharp
internal sealed class DefaultExclusivityMode : IExclusivityMode
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    public T Run<T>(Func<T> func)
    {
        if (!_semaphore.Wait(0))
            throw new InvalidOperationException("...");
        try { return func(); }
        finally { _semaphore.Release(); }
    }
}
```

---

# PART 3: SAFE COMPOSITION PATTERNS

---

## 3.1 The Golden Rule

> **Use ONE LiveDisplay as the outermost container. Compose everything else as IRenderable trees within it.**

Never try to nest Progress inside Live, Status inside Progress, or any combination of live components.

## 3.2 CRITICAL: ProgressBar is internal sealed

`Spectre.Console.ProgressBar` is `internal sealed` — it **cannot** be instantiated directly from outside the Spectre.Console assembly. Using `new ProgressBar { ... }` will produce `CS0122: 'ProgressBar' is inaccessible due to its protection level`.

To get a standalone progress bar `IRenderable`, you must create a custom replacement widget extending `Renderable`:

```csharp
public sealed class ProgressBarWidget : Renderable
{
    public double Value { get; set; }
    public double MaxValue { get; set; } = 100;
    public int? Width { get; set; }
    public Style CompletedStyle { get; set; } = new(Color.Green);
    public Style RemainingStyle { get; set; } = new(Color.Grey);
    public Style? FinishedStyle { get; set; }
    public bool ShowRemaining { get; set; } = true;
    public char CompletedChar { get; set; } = '━';
    public char RemainingChar { get; set; } = '━';
    public char AsciiCompletedChar { get; set; } = '=';
    public char AsciiRemainingChar { get; set; } = '-';

    protected override Measurement Measure(RenderOptions options, int maxWidth)
    {
        var width = Width ?? maxWidth;
        return new Measurement(Math.Min(4, maxWidth), Math.Min(width, maxWidth));
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var effectiveWidth = Math.Min(Width ?? maxWidth, maxWidth);
        if (effectiveWidth <= 0) yield break;

        var percentage = MaxValue > 0 ? Math.Clamp(Value / MaxValue, 0, 1) : 0;
        var isFinished = percentage >= 1.0;
        var completedChar = options.Unicode ? CompletedChar : AsciiCompletedChar;
        var remainingChar = options.Unicode ? RemainingChar : AsciiRemainingChar;
        var filledWidth = (int)Math.Round(effectiveWidth * percentage);
        var emptyWidth = effectiveWidth - filledWidth;
        var completedStyle = isFinished && FinishedStyle != null ? FinishedStyle : CompletedStyle;

        if (filledWidth > 0)
            yield return new Segment(new string(completedChar, filledWidth), completedStyle);
        if (emptyWidth > 0 && ShowRemaining)
            yield return new Segment(new string(remainingChar, emptyWidth), RemainingStyle);
    }
}
```

This widget is NOT thread-safe for mutation. Create new instances per frame inside a lock, or lock around both mutation and `ctx.UpdateTarget()`.

---

## 3.3 Pattern: Progress Bars Inside LiveDisplay

```csharp
await AnsiConsole.Live(new Text("Initializing..."))
    .AutoClear(false)
    .StartAsync(async ctx =>
    {
        for (int i = 0; i <= 100; i++)
        {
            var bar = new ProgressBarWidget
            {
                Value = i, MaxValue = 100,
                CompletedStyle = new Style(Color.Green),
                RemainingStyle = new Style(Color.Grey),
            };
            var table = new Table().AddColumn("").AddColumn("").HideHeaders().Border(TableBorder.None);
            table.AddRow(new Markup("[bold]Overall[/]"), bar);
            ctx.UpdateTarget(table);
            await Task.Delay(50);
        }
    });
```

## 3.4 Pattern: Multiple Concurrent Progress Bars

```csharp
public class DownloadTracker
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, double> _progress = new();
    private readonly Dictionary<string, double> _maxValues = new();

    public void AddTask(string name, double maxValue)
    {
        lock (_lock) { _progress[name] = 0; _maxValues[name] = maxValue; }
    }

    public void Update(string name, double value)
    {
        lock (_lock) { _progress[name] = value; }
    }

    public IRenderable BuildDisplay()
    {
        lock (_lock)
        {
            var table = new Table().AddColumn("Task").AddColumn("Progress").AddColumn("%")
                .Border(TableBorder.Rounded).Expand();

            foreach (var (name, value) in _progress)
            {
                var max = _maxValues[name];
                var pct = max > 0 ? (value / max * 100) : 0;
                table.AddRow(
                    new Markup($"[blue]{Markup.Escape(name)}[/]"),
                    new ProgressBarWidget { Value = value, MaxValue = max,
                        CompletedStyle = new Style(Color.Green), RemainingStyle = new Style(Color.Grey) },
                    new Markup($"[yellow]{pct:F1}%[/]")
                );
            }
            return table;
        }
    }
}
```

## 3.5 Pattern: Master + Sub-Progress (File Downloads)

```csharp
public class FileDownloadDisplay
{
    private readonly Lock _lock = new();
    private int _completedFiles;
    private readonly int _totalFiles;
    private readonly Dictionary<int, (string FileName, double Progress)> _activeSlots = new();

    public FileDownloadDisplay(int totalFiles, int maxConcurrent)
        => _totalFiles = totalFiles;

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
        lock (_lock) { _activeSlots.Remove(slot); _completedFiles++; }
    }

    public IRenderable Build()
    {
        lock (_lock)
        {
            var rows = new List<IRenderable>();

            // Master progress
            var masterGrid = new Grid().AddColumn().AddColumn().AddColumn();
            masterGrid.AddRow(
                new Markup($"[bold]Overall[/] ({_completedFiles}/{_totalFiles})"),
                new ProgressBarWidget
                {
                    Value = _completedFiles, MaxValue = _totalFiles,
                    CompletedStyle = new Style(Color.Green),
                    FinishedStyle = new Style(Color.Green, decoration: Decoration.Bold),
                    RemainingStyle = new Style(Color.Grey37),
                },
                new Markup($"[green]{(_totalFiles > 0 ? _completedFiles * 100.0 / _totalFiles : 0):F1}%[/]")
            );
            rows.Add(new Panel(masterGrid).Header("[bold blue]Progress[/]").Expand());

            // Sub-progress bars
            if (_activeSlots.Count > 0)
            {
                var subTable = new Table().AddColumn("File").AddColumn("Progress").AddColumn("%")
                    .Border(TableBorder.Simple).Expand();
                foreach (var (_, (fileName, progress)) in _activeSlots.OrderBy(x => x.Key))
                {
                    subTable.AddRow(
                        new Markup($"[dim]{Markup.Escape(fileName)}[/]"),
                        new ProgressBarWidget { Value = progress, MaxValue = 100,
                            CompletedStyle = new Style(Color.Cyan1), RemainingStyle = new Style(Color.Grey) },
                        new Markup($"[dim]{progress:F0}%[/]")
                    );
                }
                rows.Add(subTable);
            }
            return new Rows(rows);
        }
    }
}

// Usage with semaphore-gated concurrency:
var display = new FileDownloadDisplay(files.Count, maxConcurrent: 5);
await AnsiConsole.Live(display.Build())
    .AutoClear(true)
    .StartAsync(async ctx =>
    {
        var semaphore = new SemaphoreSlim(5);
        var tasks = new List<Task>();
        for (int i = 0; i < files.Count; i++)
        {
            await semaphore.WaitAsync();
            var slot = i;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    display.SetSlotActive(slot % 5, files[slot]);
                    // ... download with progress updates ...
                    display.CompleteSlot(slot % 5);
                    ctx.UpdateTarget(display.Build());
                }
                finally { semaphore.Release(); }
            }));
        }
        await Task.WhenAll(tasks);
    });
```

## 3.6 Pattern: Status-Like Spinner Inside LiveDisplay

```csharp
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
                var frame = spinner.Frames[spinnerIndex++ % spinner.Frames.Count];
                ctx.UpdateTarget(new Markup($"[yellow]{frame}[/] [bold]{Markup.Escape(statusText)}[/]"));
                await Task.Delay(spinner.Interval, cts.Token);
            }
        }, cts.Token);

        statusText = "Downloading data...";
        await Task.Delay(2000);
        statusText = "Processing...";
        await Task.Delay(1000);

        cts.Cancel();
        try { await refreshTask; } catch (OperationCanceledException) { }
    });
```

## 3.7 Pattern: Layout-Based Dashboard

```csharp
await AnsiConsole.Live(new Text(""))
    .StartAsync(async ctx =>
    {
        var layout = new Layout("Root")
            .SplitRows(
                new Layout("Header").Size(3),
                new Layout("Body").SplitColumns(
                    new Layout("Left").Ratio(1),
                    new Layout("Right").Ratio(2)),
                new Layout("Footer").Size(3));

        layout["Header"].Update(new Panel(new Markup("[bold blue]Dashboard[/]")).Expand());
        layout["Left"].Update(new Panel(new Markup("Status: [green]Online[/]")).Header("System"));
        layout["Right"].Update(new Panel(new Table()
            .AddColumn("Metric").AddColumn("Value")
            .AddRow("CPU", "45%").AddRow("Memory", "2.1 GB")).Header("Metrics"));
        layout["Footer"].Update(new Panel(new Markup("[dim]Press Ctrl+C to exit[/]")).Expand());

        ctx.UpdateTarget(layout);

        while (!cancellationToken.IsCancellationRequested)
        {
            ctx.Refresh();
            await Task.Delay(1000, cancellationToken);
        }
    });
```

---

# PART 4: CUSTOM CONTROLS GUIDE

---

## 4.1 Three Categories of Custom Controls

### Category 1: Static Renderables
Implement `IRenderable`, render once:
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

### Category 2: Live Controls
Use `LiveDisplay` internally, update over time:
```csharp
public class MyLiveControl<TState> where TState : class
{
    private readonly IAnsiConsole _console;
    private readonly Lock _stateLock = new();
    private TState _state;

    public async Task RunAsync(Func<IMyContext, Task> action, CancellationToken ct = default)
    {
        await _console.Live(BuildRenderable())
            .AutoClear(false)
            .StartAsync(async ctx =>
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var refreshTask = AutoRefreshAsync(ctx, cts.Token);
                try { await action(new MyContext(this, ctx)); }
                finally
                {
                    cts.Cancel();
                    try { await refreshTask; } catch (OperationCanceledException) { }
                }
            });
    }

    internal IRenderable BuildRenderable()
    {
        lock (_stateLock) { return BuildFromState(_state); }
    }
}
```

### Category 3: Composite Controls
Combine multiple Spectre widgets, delegating Render to composed widgets:
```csharp
public class StatusPanel : Renderable
{
    private readonly List<(string Label, IRenderable Widget)> _items = new();

    public StatusPanel AddItem(string label, IRenderable widget)
    {
        _items.Add((label, widget));
        return this;
    }

    protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var grid = new Grid();
        grid.AddColumn(); grid.AddColumn();
        foreach (var (label, widget) in _items)
            grid.AddRow(new Markup($"[bold]{Markup.Escape(label)}[/]"), widget);
        var panel = new Panel(grid).Header("[bold]Status[/]").Expand();
        return ((IRenderable)panel).Render(options, maxWidth);
    }
}
```

## 4.2 Key Rules for Live Controls
1. **One LiveDisplay per control** — Never nest
2. **Lock all shared state** — Mutable widgets are NOT thread-safe
3. **Build new IRenderable trees on refresh** — Or lock when mutating existing ones
4. **Use `ctx.UpdateTarget()` for full rebuilds** — Safest approach
5. **Use `ctx.Refresh()` for mutable widget updates** — Requires external locking

## 4.3 The IRenderable Contract
- `Measure()` MUST be pure — no side effects, no state changes
- `Render()` SHOULD be pure — return segments based on current state
- Both can be called multiple times per frame
- Both can be called from the render lock thread

## 4.4 Mutable vs Immutable Renderables
**Mutable** (Table, Grid, Tree): Can be modified after creation. Require locking if accessed from multiple threads.
**Effectively Immutable** (Markup, Text, Panel wrapping string): Thread-safe to read. Unsafe to modify.
**Recommendation**: For live controls, prefer building NEW renderable trees each refresh.

## 4.5 Testing Custom Controls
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

---

# PART 5: TYPE SAFETY AND THREAD SAFETY PITFALLS

---

## Pitfall 1: Nesting Live Components
**Symptom**: `InvalidOperationException`
```csharp
// WRONG
await AnsiConsole.Live(table).StartAsync(async ctx =>
{
    await AnsiConsole.Progress().StartAsync(async pCtx => { });  // THROWS!
});
```

## Pitfall 2: Unsynchronized Widget Mutation
**Symptom**: Garbled output, IndexOutOfRangeException
```csharp
// WRONG — Table is not thread-safe
Parallel.For(0, 10, i => { table.AddRow($"Item {i}"); ctx.Refresh(); });

// CORRECT — Lock around mutations
Parallel.For(0, 10, i => { lock (lk) { table.AddRow($"Item {i}"); ctx.Refresh(); } });

// ALSO CORRECT — Rebuild renderable tree each frame
items.Add($"Item {i}");
var newTable = new Table().AddColumn("Name");
foreach (var item in items.ToArray()) newTable.AddRow(item);
ctx.UpdateTarget(newTable);
```

## Pitfall 3: Markup Injection
```csharp
// WRONG — brackets in user input crash markup parser
AnsiConsole.MarkupLine($"[green]{userInput}[/]");

// CORRECT
AnsiConsole.MarkupLineInterpolated($"[green]{userInput}[/]");
AnsiConsole.MarkupLine($"[green]{Markup.Escape(userInput)}[/]");
```

## Pitfall 4: Using Static AnsiConsole in Libraries
```csharp
// WRONG — Hard dependency, untestable
public class MyService { public void Report() => AnsiConsole.MarkupLine("[green]Done![/]"); }

// CORRECT — Accept IAnsiConsole
public class MyService
{
    private readonly IAnsiConsole _console;
    public MyService(IAnsiConsole console) => _console = console;
    public void Report() => _console.MarkupLine("[green]Done![/]");
}
```

## Pitfall 5: Blocking the Render Thread
```csharp
// WRONG — Thread.Sleep blocks spinner animation
await AnsiConsole.Status().StartAsync("Working", async ctx => { Thread.Sleep(5000); });

// CORRECT — Use async
await AnsiConsole.Status().StartAsync("Working", async ctx => { await Task.Delay(5000); });
```

## Pitfall 6: Forgetting to Refresh
```csharp
// After mutating widgets, call ctx.Refresh() for immediate update
table.AddRow("New row");
ctx.Refresh();  // Without this, up to 100ms delay
```

## Pitfall 7: Excessive Object Creation Per Frame
```csharp
// For high-frequency updates, reuse mutable widgets with locking instead of rebuilding
var bar = new ProgressBarWidget { MaxValue = 100 };
lock (renderLock) { bar.Value = pct; ctx.Refresh(); }
```

## Pitfall 8: Ignoring Terminal Capabilities
```csharp
protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
{
    var ch = options.Capabilities.Unicode ? '░' : '#';
    yield return new Segment(new string(ch, maxWidth), style);
}
```

## Pitfall 9: ProgressTask Thread Safety
`ProgressTask.Increment()` IS thread-safe (has internal locking). Multiple threads can safely update different tasks. `ProgressContext.AddTask()` also uses `_taskLock` internally.

## Pitfall 10: AnsiWriter Lifecycle
Creating `AnsiWriter` is expensive — cache and reuse instances.

---

## Thread Safety Decision Matrix

| Scenario | Safe? | Solution |
|----------|-------|----------|
| Multiple threads → one ProgressTask | ✅ | ProgressTask has internal locking |
| Multiple threads → different ProgressTasks | ✅ | Each task has own lock |
| Multiple threads → Table.AddRow() | ❌ | Lock externally or rebuild |
| Multiple threads → ctx.Refresh() | ✅ | Uses internal lock + ControlCode |
| Multiple threads → ctx.UpdateTarget() | ✅ | Uses internal lock |
| Progress inside LiveDisplay | ❌ | Use ProgressBarWidget inside LiveDisplay |
| Status inside LiveDisplay | ❌ | Build spinner manually |
| Prompt during any live component | ❌ | Collect input before starting |
| Two LiveDisplay instances | ❌ | Use one with Layout |

---

## Common Anti-Patterns Summary

| Anti-Pattern | Problem | Fix |
|-------------|---------|-----|
| `Progress` inside `LiveDisplay` | `InvalidOperationException` — both acquire exclusivity semaphore | Use `ProgressBarWidget` inside `LiveDisplay` |
| `new ProgressBar()` | `CS0122` — `ProgressBar` is `internal sealed` | Build custom `ProgressBarWidget` extending `Renderable` |
| Mutating shared `Table` from worker threads | Race conditions, corrupted output | Create new `Table` per frame inside `Build()` lock |
| `AnsiConsole.Prompt()` during `Live`/`Progress` | `InvalidOperationException` | Collect all input before starting any live component |
| Sharing widget instances across frames | Thread-unsafe mutations, visual glitches | Create new widget trees each call to `Build()` |
| `AutoClear(false)` then writing summary | Ghost whitespace from previous frame height | Use `AutoClear(true)` then `console.Write(summary)` separately |

---

## Custom Control Checklist

When building a custom control, ensure:
- [ ] Implements `IRenderable` or extends `Renderable`
- [ ] `Measure()` is pure — no side effects, no state mutations
- [ ] `Render()` respects `maxWidth` and doesn't overflow
- [ ] Checks `options.Capabilities.Unicode` for fallback rendering
- [ ] All mutable state is protected by locks if used in live context
- [ ] Accepts `IAnsiConsole` parameter for testability
- [ ] Has tests using `TestConsole` from `Spectre.Console.Testing`

---

## Links
- **GitHub**: https://github.com/spectreconsole/spectre.console
- **Docs**: https://spectreconsole.net
- **NuGet**: https://www.nuget.org/packages/Spectre.Console
