# Status Display

## Overview
Animated spinner with status messages for indeterminate operations. Status is built on top of Progress internally.

## CRITICAL THREAD SAFETY WARNING
**Status displays are NOT thread safe. Using them together with other interactive components such as prompts, progress displays, live displays, or other status displays is NOT supported.**

## Basic Usage

```csharp
await AnsiConsole.Status()
    .StartAsync("Working...", async ctx =>
    {
        await Task.Delay(2000);
        ctx.Status("Almost done...");
        await Task.Delay(1000);
    });
```

## API

### Creating Status
```csharp
AnsiConsole.Status()
    .Spinner(Spinner.Known.Dots)
    .SpinnerStyle(Style.Parse("bold yellow"))
    .AutoRefresh(true)
    .StartAsync("Processing...", async ctx => { ... });
```

### Start Methods
- `Start(string status, Action<StatusContext>)` — Synchronous
- `Start<T>(string status, Func<StatusContext, T>)` — With return
- `StartAsync(string status, Func<StatusContext, Task>)` — Async
- `StartAsync<T>(string status, Func<StatusContext, Task<T>>)` — Async with return

### StatusContext Methods
- `ctx.Status(string)` — Update status message (supports markup)
- `ctx.Spinner(Spinner)` — Change spinner animation at runtime
- `ctx.SpinnerStyle(Style)` — Change style at runtime
- `ctx.Refresh()` — Manual refresh

## Configuration
- `.Spinner(Spinner.Known.Dots)` — Set spinner type (90 available)
- `.SpinnerStyle(Style.Parse("bold yellow"))` — Set style
- `.AutoRefresh(bool)` — Control auto-refresh (default true)

## Available Spinners (90 types)
Including: Dots, Star, Arc, Arrow, Ascii, Balloon, BetaWave, Binary, Bounce, BouncingBall, BouncingBar, Christmas, Circle, Clock, Default, DwarfFortress, Earth, Flip, GrowHorizontal, GrowVertical, Hamburger, Hearts, Line, Material, Moon, Noise, Pipe, Point, Pong, Runner, Sand, Shark, SimpleDots, Smiley, SoccerHeader, Speaker, SquareCorners, Star, TimeTravel, Toggle (variants 2-13), Triangle, Weather, and more.

## Internal Architecture

### Status is Built on Progress
This is a critical architectural insight:

```
Status.StartAsync<T>:
1. Creates a SpinnerColumn with configured spinner and style
2. Creates a new Progress instance with AutoClear=true
3. Sets columns to [SpinnerColumn, TaskDescriptionColumn]
4. Calls progress.StartAsync(...)
5. Inside the progress callback, adds a single task
6. Wraps task in StatusContext
```

### StatusContext Delegation
- `Status` property → Sets the progress task's `Description`
- `Spinner` / `SpinnerStyle` → Modifies the `SpinnerColumn`
- `Refresh()` → Delegates to `ProgressContext.Refresh()`

This means Status inherits all of Progress's threading model, exclusivity, and rendering pipeline.

## Markup in Status
```csharp
await AnsiConsole.Status()
    .StartAsync("[blue]Connecting[/]...", async ctx =>
    {
        ctx.Status("[blue]Connecting to [bold]server[/][/]...");
        await ConnectAsync();

        ctx.Status("[green]Connected![/] Processing...");
        await ProcessAsync();
    });
```
