# Exception Rendering

## Basic Usage
```csharp
try
{
    DoSomething();
}
catch (Exception ex)
{
    AnsiConsole.WriteException(ex);
}
```

## Format Options
```csharp
AnsiConsole.WriteException(ex, ExceptionFormats.ShortenPaths);
AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
AnsiConsole.WriteException(ex, ExceptionFormats.ShowLinks);
```

### ExceptionFormats Flags
- `ExceptionFormats.Default` — Standard formatting
- `ExceptionFormats.ShortenPaths` — Readable shortened file paths
- `ExceptionFormats.ShortenTypes` — Shortened type names
- `ExceptionFormats.ShortenMethods` — Shortened method names
- `ExceptionFormats.ShortenEverything` — Maximum shortening
- `ExceptionFormats.ShowLinks` — Clickable source file links

Flags can be combined: `ExceptionFormats.ShortenPaths | ExceptionFormats.ShowLinks`

## Custom Styling
```csharp
AnsiConsole.WriteException(ex, new ExceptionSettings
{
    Format = ExceptionFormats.ShortenEverything | ExceptionFormats.ShowLinks,
    Style = new ExceptionStyle
    {
        Exception = new Style(Color.Red),
        Message = new Style(Color.White),
        Method = new Style(Color.Yellow),
        ParameterName = new Style(Color.Cyan),
        ParameterType = new Style(Color.Blue),
        Path = new Style(Color.Grey),
        LineNumber = new Style(Color.Blue),
        Parenthesis = new Style(Color.Grey),
        Dimmed = new Style(Color.Grey),
        NonEmphasized = new Style(Color.Silver),
    }
});
```
