# Prompts

## CRITICAL THREAD SAFETY WARNING
**Prompts are NOT thread safe. Using them together with other interactive components such as progress displays, status displays, live displays, or other prompts is NOT supported.**

## TextPrompt
Free-form text input with validation and type conversion.

### Quick API
```csharp
var name = AnsiConsole.Ask<string>("What's your [green]name[/]?");
var age = AnsiConsole.Ask<int>("How [green]old[/] are you?");
var confirm = AnsiConsole.Confirm("Continue?");
```

### Full API
```csharp
var fruit = AnsiConsole.Prompt(
    new TextPrompt<string>("What's your [green]favorite fruit[/]?")
        .DefaultValue("Apple")
        .ShowDefaultValue()
        .AddChoice("Apple")
        .AddChoice("Banana")
        .AddChoice("Orange")
        .ShowChoices()
        .Validate(input =>
        {
            return input.Length >= 2
                ? ValidationResult.Success()
                : ValidationResult.Error("[red]Must be at least 2 characters[/]");
        }));
```

### Secret Input
```csharp
var password = AnsiConsole.Prompt(
    new TextPrompt<string>("Enter [green]password[/]:")
        .Secret()          // Mask with *
        .Secret('●')       // Custom mask char
        .Secret(null));    // No echo at all
```

### Type Conversion
Automatic for `int`, `decimal`, `DateTime`, `Guid`, and custom types with `TypeConverter` attribute.

## SelectionPrompt
Single selection from a list with keyboard navigation.

```csharp
var fruit = AnsiConsole.Prompt(
    new SelectionPrompt<string>()
        .Title("Pick a [green]fruit[/]:")
        .PageSize(10)
        .WrapAround(true)
        .AddChoices(new[] { "Apple", "Banana", "Cherry", "Date" })
        .EnableSearch()
        .SearchPlaceholderText("Type to filter...")
        .HighlightStyle(new Style(Color.Green)));
```

### Hierarchical Groups
```csharp
var selection = AnsiConsole.Prompt(
    new SelectionPrompt<string>()
        .Title("Select a language:")
        .AddChoiceGroup("Compiled", "C#", "Java", "Go", "Rust")
        .AddChoiceGroup("Interpreted", "Python", "Ruby", "JavaScript")
        .Mode(SelectionMode.Leaf));  // Only leaves selectable
```

### Custom Display
```csharp
var user = AnsiConsole.Prompt(
    new SelectionPrompt<User>()
        .Title("Select user:")
        .UseConverter(u => $"{u.Name} ({u.Email})"));
```

## MultiSelectionPrompt
Multiple selections with checkboxes (Space to toggle, Enter to confirm).

```csharp
var fruits = AnsiConsole.Prompt(
    new MultiSelectionPrompt<string>()
        .Title("Select [green]fruits[/]:")
        .PageSize(10)
        .Required()
        .AddChoices(new[] { "Apple", "Banana", "Cherry", "Date" })
        .Select("Apple")  // Pre-selected
        .Select("Cherry")
        .InstructionsText("[grey](Press [blue]<space>[/] to toggle, [green]<enter>[/] to accept)[/]"));
```

### Async Prompts
All prompts support async via `.ShowAsync(IAnsiConsole, CancellationToken)`:

```csharp
var result = await new TextPrompt<string>("Input:")
    .ShowAsync(AnsiConsole.Console, CancellationToken.None);
```
