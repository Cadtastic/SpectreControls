# Display Widgets

## Rule
Horizontal dividers/section separators.

```csharp
var rule = new Rule("[yellow]Section Title[/]");
rule.Justification = Justify.Left;
rule.Border = BoxBorder.Double;
rule.Style = Style.Parse("green");
AnsiConsole.Write(rule);
```

### Properties
- `Title` — Optional section title with markup
- `Border` — Square, Double, Heavy, Rounded, ASCII
- `Justification` — Left, Center, Right
- `Style` — Line color/style

## Padder
Adds padding around any renderable.

```csharp
var padded = new Padder(new Markup("[green]Content[/]"), new Padding(4, 2));
AnsiConsole.Write(padded);
```

### Constructors
- `Padder(IRenderable child)` — Default 1,1,1,1 padding
- `Padder(IRenderable child, Padding padding)`

### Padding Constructors
- `Padding(3)` — Uniform all sides
- `Padding(4, 2)` — Horizontal, vertical
- `Padding(2, 1, 6, 1)` — Left, top, right, bottom

### Extension Methods
`.PadLeft(int)`, `.PadRight(int)`, `.PadTop(int)`, `.PadBottom(int)`

## Align
Positions content within defined space.

```csharp
AnsiConsole.Write(Align.Center(new Markup("[bold]Centered![/]")));
AnsiConsole.Write(Align.Right(new Panel("Right-aligned"), VerticalAlignment.Bottom));
```

### Static Factories
- `Align.Left(IRenderable, VerticalAlignment?)`
- `Align.Center(IRenderable, VerticalAlignment?)`
- `Align.Right(IRenderable, VerticalAlignment?)`

### Extensions
- `TopAligned()`, `MiddleAligned()`, `BottomAligned()`
- `Width(int?)`, `Height(int?)`

## FigletText
Large ASCII art text banners using FIGlet fonts.

```csharp
AnsiConsole.Write(new FigletText("Hello!")
    .Color(Color.Green)
    .Centered());
```

### Custom Fonts
```csharp
var font = FigletFont.Load("path/to/custom.flf");
AnsiConsole.Write(new FigletText(font, "Custom!"));
```

### Properties
- `Color` — Text color
- `Justification` — Left, Center, Right
- `Pad` — Whether to pad output

## BarChart
Horizontal bars with labels and values.

```csharp
AnsiConsole.Write(new BarChart()
    .Label("[green bold]Sales[/]")
    .CenterLabel()
    .AddItem("Jan", 50, Color.Green)
    .AddItem("Feb", 80, Color.Blue)
    .AddItem("Mar", 65, Color.Red)
    .WithMaxValue(100));
```

### Methods
- `Label(string)` — Chart title with markup
- `AddItem(string label, double value, Color color)`
- `AddItems(IEnumerable)` — Bulk add
- `UseValueFormatter(Func<double, string>)` — Custom value display
- `WithMaxValue(double)` — Set scale maximum
- `CenterLabel()`, `LeftAlignLabel()`, `RightAlignLabel()`
- `ShowValues()`, `HideValues()`

## BreakdownChart
Proportional data as a single horizontal bar divided into colored segments.

```csharp
AnsiConsole.Write(new BreakdownChart()
    .AddItem("C#", 78, Color.Green)
    .AddItem("Python", 15, Color.Blue)
    .AddItem("Other", 7, Color.Grey)
    .ShowPercentage());
```

## Calendar
Monthly calendars with highlighted dates.

```csharp
var calendar = new Calendar(2024, 12);
calendar.AddCalendarEvent(2024, 12, 25);
calendar.HighlightStyle(Style.Parse("bold red"));
AnsiConsole.Write(calendar);
```

## JsonText
JSON data with syntax highlighting. Requires `Spectre.Console.Json` package.

```csharp
var json = new JsonText("{\"name\": \"Alice\", \"age\": 30}");
json.MemberColor(Color.Yellow);
json.StringColor(Color.Green);
json.NumberColor(Color.Blue);
AnsiConsole.Write(new Panel(json).Header("JSON Data"));
```

## Canvas
Pixel-level drawing on the console.

```csharp
var canvas = new Canvas(16, 16);
for (var i = 0; i < 16; i++)
{
    canvas.SetPixel(i, i, Color.Green);
    canvas.SetPixel(15 - i, i, Color.Red);
}
AnsiConsole.Write(canvas);
```

### Properties
- `MaxWidth` — Maximum render width
- `PixelWidth` — Characters per pixel (default 2)
- `Scale` — Whether to scale down if too large
- `Width`, `Height` — Canvas dimensions

## CanvasImage
Displays image files in console. Requires `Spectre.Console.ImageSharp` package.

```csharp
var image = new CanvasImage("photo.png");
image.MaxWidth(32);
AnsiConsole.Write(image);
```

### Loading Sources
- File path, byte array, or stream

### Methods
- `MaxWidth(int)`, `NoMaxWidth()`
- `PixelWidth(int)` — Characters per pixel
- `Mutate(Action<IImageProcessingContext>)` — ImageSharp transformations

### Resampling
Bicubic (default, highest quality), Bilinear, Nearest Neighbor
