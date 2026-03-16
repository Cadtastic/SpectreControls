# Getting Started with Spectre.Console

## Overview
Spectre.Console is a .NET library for creating beautiful, rich console applications. It provides widgets, live rendering, prompts, and styling capabilities.

## Installation

```bash
dotnet new console -n MySpectreApp
cd MySpectreApp
dotnet add package Spectre.Console
```

## Additional Packages
- `Spectre.Console.ImageSharp` — Required for `CanvasImage` widget (image rendering)
- `Spectre.Console.Testing` — Required for unit testing with `TestConsole`
- `Spectre.Console.Json` — JSON syntax highlighting
- `Spectre.Console.Cli` — Command-line argument parsing framework

## Prerequisites
- .NET 6.0 or later
- Basic C# knowledge

## Core Concepts

### IAnsiConsole
The central interface for all console operations. Accept `IAnsiConsole` as a parameter for testability:

```csharp
// Production code
public void PrintGreeting(IAnsiConsole console, string name)
{
    console.MarkupLine($"[green]Hello, {Markup.Escape(name)}![/]");
}

// Usage
PrintGreeting(AnsiConsole.Console, "World");

// Testing
var testConsole = new TestConsole();
PrintGreeting(testConsole, "Test");
Assert.Contains("Hello, Test!", testConsole.Output);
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
