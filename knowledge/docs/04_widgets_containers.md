# Container Widgets

## Panel
Bordered boxes around content with customizable headers, padding, and styles.

```csharp
var panel = new Panel("Hello, World!");
panel.Header = new PanelHeader("My Panel");
panel.Border = BoxBorder.Rounded;
panel.BorderColor(Color.Green);
panel.Padding(2, 1, 2, 1);
AnsiConsole.Write(panel);
```

### Constructor
Accepts `string` or `IRenderable` — any widget can be placed inside a panel.

### Features
- `Header(string)` with `.Justify` alignment (Left, Center, Right)
- `Border` — BoxBorder.Square (default), .Rounded, .Heavy, .Double, .None, .Ascii
- `BorderColor(Color)` — Border color
- `Padding(left, top, right, bottom)` — Inner padding
- `Expand()` — Fills available width
- `Width` and `Height` properties
- Supports nesting other panels/widgets

### Nesting Example
```csharp
var inner = new Panel("Inner content");
inner.Border = BoxBorder.Rounded;

var outer = new Panel(inner);
outer.Header = new PanelHeader("Outer");
outer.Border = BoxBorder.Double;
AnsiConsole.Write(outer);
```

## Table
Structured data in rows and columns.

```csharp
var table = new Table();
table.AddColumn("Name");
table.AddColumn(new TableColumn("Age").Centered());
table.AddRow("Alice", "30");
table.AddRow("Bob", "25");
table.Border = TableBorder.Rounded;
AnsiConsole.Write(table);
```

### Core API
- `AddColumn(string)` / `AddColumn(TableColumn)`
- `AddRow(params IRenderable[])` / `AddRow(params string[])`
- `UpdateCell(row, col, IRenderable)` — Modify existing cells
- `InsertRow(index, params IRenderable[])` — Insert at position
- `RemoveRow(index)` — Remove a row

### 18 Border Styles
Ascii, Ascii2, AsciiDoubleHead, Double, DoubleEdge, Heavy, HeavyEdge, HeavyHead, Horizontal, Markdown, Minimal, MinimalDoubleHead, MinimalHeavyHead, None, Rounded, Simple, SimpleHeavy, Square

### Column Configuration
- `LeftAligned()`, `Centered()`, `RightAligned()`
- `NoWrap()` — Prevent wrapping
- `Width(int)` — Fixed width
- `Padding(left, right)` — Column padding

### Features
- `Title(string)` / `Caption(string)` — With markup support
- `HideHeaders()` — Hide column headers
- `ShowRowSeparators()` — Add row dividers
- `Expand()` — Fill available width
- Nested tables/widgets in cells

### Embedding Widgets in Table Cells
```csharp
var table = new Table();
table.AddColumn("Info");
table.AddColumn("Chart");
table.AddRow(
    new Markup("[bold]Sales Data[/]"),
    new BarChart()
        .AddItem("Jan", 50, Color.Green)
        .AddItem("Feb", 80, Color.Blue)
);
```

## Grid
Rows and columns without visible borders.

```csharp
var grid = new Grid();
grid.AddColumn();
grid.AddColumn();
grid.AddRow("Name:", "Alice");
grid.AddRow("Age:", "30");
AnsiConsole.Write(grid);
```

### API
- `AddColumn()` / `AddColumns(int count)`
- `AddRow(params IRenderable[])`
- `AddEmptyRow()`
- `Width(int?)` — Constrain dimensions
- `Expand` property

### Column Config
`GridColumn { Width = value }`, `Justify`, `Padding`, `NoWrap`

## Columns
Side-by-side content with automatic width distribution and responsive wrapping.

```csharp
var items = new[] { "Item 1", "Item 2", "Item 3", "Item 4" };
AnsiConsole.Write(new Columns(items));
```

### Properties
- `Expand` (default true)
- `Padding`

## Rows
Stacks renderables vertically.

```csharp
AnsiConsole.Write(new Rows(
    new Markup("[green]First[/]"),
    new Rule(),
    new Markup("[blue]Second[/]")
));
```

## Layout
Divides console space into named sections with splits.

```csharp
var layout = new Layout("Root")
    .SplitColumns(
        new Layout("Left").Size(30),
        new Layout("Right")
            .SplitRows(
                new Layout("Top"),
                new Layout("Bottom")
            )
    );

layout["Left"].Update(new Panel("Left Panel"));
layout["Top"].Update(new Panel("Top Panel"));
layout["Bottom"].Update(new Panel("Bottom Panel"));
AnsiConsole.Write(layout);
```

### Methods
- `SplitColumns(params Layout[])` / `SplitRows(params Layout[])`
- `Update(IRenderable)` — Modify section content
- `GetLayout(string name)` or indexer `["name"]`
- `Size(int)` — Fixed dimension
- `Ratio(int)` — Proportional distribution
- `MinimumSize(int)` — Minimum readable size

### Properties
- `IsVisible` — Show/hide section
- `Ratio`, `Size`, `MinimumSize`
