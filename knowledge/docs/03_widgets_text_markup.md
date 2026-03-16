# Text and Markup Widgets

## Text Widget
Renders styled text with programmatic control over formatting.

```csharp
var text = new Text("Hello, World!", new Style(Color.Green));
text.Justification = Justify.Center;
text.Overflow = Overflow.Ellipsis;
AnsiConsole.Write(text);
```

### Properties
- `Length` — Character count
- `Lines` — Line count
- `Justification` — Left, Center, Right
- `Overflow` — Fold (default, wraps), Crop (truncates), Ellipsis (truncates with ...)

### Methods
- `LeftJustified()`, `Centered()`, `RightJustified()`

## Markup Widget
Renders styled text using inline markup syntax.

### Quick Output
```csharp
AnsiConsole.MarkupLine("[green]Hello[/], [bold red]World[/]!");
AnsiConsole.MarkupLineInterpolated($"User: [green]{Markup.Escape(userName)}[/]");
```

### Reusable Object
```csharp
var markup = new Markup("[bold yellow]Warning:[/] Something happened");
AnsiConsole.Write(markup);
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
| Strikethrough | `[strikethrough]text[/]` | Strikethrough text |
| Dim | `[dim]text[/]` | Dimmed text |
| Invert | `[invert]text[/]` | Swapped fg/bg |
| Conceal | `[conceal]text[/]` | Hidden text |
| Blink | `[slowblink]text[/]` | Slow blink |
| Link | `[link=URL]text[/]` | Clickable hyperlink |
| Combined | `[bold red on black]text[/]` | Multiple styles |
| Nested | `[bold][red]text[/][/]` | Layered tags |
| Emoji | `:thumbsup:` | 1,324 available emojis |

### Escaping
- `[[` and `]]` for literal brackets in markup strings
- `Markup.Escape(string)` — Escapes all markup in text
- `Markup.Remove(string)` — Strips all tags for plain text
- `MarkupLineInterpolated($"...")` — Auto-escapes interpolated values

### IMPORTANT: Always escape user input
```csharp
// WRONG — will crash if userName contains brackets
AnsiConsole.MarkupLine($"[green]{userName}[/]");

// CORRECT — auto-escapes
AnsiConsole.MarkupLineInterpolated($"[green]{userName}[/]");

// ALSO CORRECT — manual escape
AnsiConsole.MarkupLine($"[green]{Markup.Escape(userName)}[/]");
```

## TextPath Widget
Displays file paths with intelligent truncation and component styling.

```csharp
var path = new TextPath("/home/user/documents/project/file.txt");
path.RootColor(Color.Red);
path.SeparatorColor(Color.Green);
path.StemColor(Color.Blue);
path.LeafColor(Color.Yellow);
AnsiConsole.Write(path);
```

### Smart Truncation
Preserves root and leaf, replaces middle segments with ellipsis when space is limited.

### Alignment
`LeftJustified()`, `Centered()`, `RightJustified()`
