# Styling Reference

## Colors

### Named Colors (291 available)
Common: Red, Green, Blue, Yellow, Cyan, Magenta, White, Black, Grey, Silver, Maroon, Olive, Navy, Purple, Teal, Orange, DarkRed, DarkGreen, DarkBlue, etc.

### Color Formats
```csharp
// Named
new Style(Color.Green);
Style.Parse("green");

// Hex
new Style(Color.FromHex("#FFA500"));
// In markup: [#FFA500]text[/]

// RGB
new Style(new Color(255, 165, 0));
// In markup: [rgb(255,165,0)]text[/]

// Background
new Style(Color.White, Color.Blue);
// In markup: [white on blue]text[/]
```

### Color Degradation
The library automatically degrades colors for terminals with limited color support:
- TrueColor (16M) → 256 → 16 → 8 → None

## Text Decorations

| Decoration | Markup | Description |
|------------|--------|-------------|
| Bold | `[bold]` | Bold text |
| Dim | `[dim]` | Dim/faint text |
| Italic | `[italic]` | Italic text |
| Underline | `[underline]` | Underlined text |
| Invert | `[invert]` | Swap fg/bg |
| Conceal | `[conceal]` | Hidden text |
| SlowBlink | `[slowblink]` | Slow blink |
| RapidBlink | `[rapidblink]` | Rapid blink |
| Strikethrough | `[strikethrough]` | Line through text |
| Link | `[link=url]` | Clickable link |

**Warning**: Terminal support for decorations varies. Test across target terminals.

## Style Object
```csharp
// Constructor
var style = new Style(
    foreground: Color.Green,
    background: Color.Black,
    decoration: Decoration.Bold | Decoration.Italic
);

// Parsing
var style = Style.Parse("bold green on black");

// Combining
var combined = style.Combine(otherStyle);
```

## Emoji
1,324 emojis available via `:emoji_name:` syntax in markup:
```csharp
AnsiConsole.MarkupLine(":check_mark: Done!");
AnsiConsole.MarkupLine(":warning: Caution!");
AnsiConsole.MarkupLine(":rocket: Launching!");
```

Font support required for color emoji. Cross-platform appearance varies.

## Emoji Programmatic Access
```csharp
var emoji = Emoji.Known.CheckMark;
```

## Box Borders (6 styles)
- `BoxBorder.Ascii` — ASCII characters
- `BoxBorder.Double` — Double lines
- `BoxBorder.Heavy` — Heavy/thick lines
- `BoxBorder.None` — No border
- `BoxBorder.Rounded` — Rounded corners
- `BoxBorder.Square` — Square corners (default)

### Custom Box Borders
Extend the `BoxBorder` class and override `GetBoxBorderParts()`.

## Table Borders (18 styles)
Ascii, Ascii2, AsciiDoubleHead, Double, DoubleEdge, Heavy, HeavyEdge, HeavyHead, Horizontal, Markdown, Minimal, MinimalDoubleHead, MinimalHeavyHead, None, Rounded, Simple, SimpleHeavy, Square

## Tree Guides (4 styles)
- `TreeGuide.Ascii` — ASCII
- `TreeGuide.Line` — Single line (default)
- `TreeGuide.DoubleLine` — Double line
- `TreeGuide.BoldLine` — Bold line

### Custom Tree Guides
Extend the `TreeGuide` class.

## AnsiWriter (Lightweight API)
For writing ANSI/VT sequences without the full framework.

```csharp
var writer = new AnsiWriter(Console.Out);

writer
    .Decoration(Decoration.Bold | Decoration.Italic)
    .Foreground(Color.Yellow)
    .Write("Bold yellow text")
    .ResetStyle()
    .WriteLine();

writer.Markup("[green]Markup text[/]");
```

**Warning**: Creating an AnsiWriter is expensive — cache and reuse them.

### .NET 10+ System.Console Extensions
```csharp
Console.Markup("[yellow]Hello[/]");
Console.MarkupLine("[blue]World[/]");
Console.Ansi(writer => writer.Foreground(Color.Yellow).Write("text").ResetStyle());
```
