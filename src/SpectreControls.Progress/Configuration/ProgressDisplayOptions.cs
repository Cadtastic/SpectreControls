using Microsoft.Extensions.Configuration;
using Spectre.Console;

namespace SpectreControls.Progress.Configuration;

/// <summary>
/// Top-level configuration for the concurrent task progress display.
/// Bindable to appsettings.json via Microsoft.Extensions.Configuration or settable in code.
///
/// Supports three configuration patterns:
/// <list type="number">
///   <item>Code-behind only: <c>new ProgressDisplayOptions { MaxConcurrent = 10 }</c></item>
///   <item>Named profiles in appsettings.json: <c>ProgressDisplayOptions.FromConfiguration(config, "Upload")</c></item>
///   <item>Profile + code overrides: <c>options.With(o => o.PanelHeader = "My Upload")</c></item>
/// </list>
/// </summary>
public sealed class ProgressDisplayOptions
{
    /// <summary>Maximum number of tasks running concurrently.</summary>
    public int MaxConcurrent { get; set; } = 5;

    /// <summary>Display refresh rate in milliseconds.</summary>
    public int RefreshRateMs { get; set; } = 80;

    /// <summary>Whether to clear the live display area when all tasks complete.</summary>
    public bool AutoClear { get; set; } = true;

    /// <summary>Header text for the progress panel.</summary>
    public string PanelHeader { get; set; } = "Task Progress";

    /// <summary>Number of recently completed task names to show.</summary>
    public int RecentCompletionsToShow { get; set; } = 3;

    /// <summary>Whether to show the status text column for active tasks.</summary>
    public bool ShowStatusColumn { get; set; } = true;

    /// <summary>Master (overall) progress bar styling.</summary>
    public MasterBarStyle MasterBar { get; set; } = new();

    /// <summary>Per-slot progress bar styling.</summary>
    public SlotBarStyle SlotBar { get; set; } = new();

    /// <summary>Indeterminate progress bar styling.</summary>
    public IndeterminateStyle Indeterminate { get; set; } = new();

    /// <summary>
    /// Create a deep clone of this options instance.
    /// Useful for creating a variant without modifying the original.
    /// </summary>
    public ProgressDisplayOptions Clone() => new()
    {
        MaxConcurrent = MaxConcurrent,
        RefreshRateMs = RefreshRateMs,
        AutoClear = AutoClear,
        PanelHeader = PanelHeader,
        RecentCompletionsToShow = RecentCompletionsToShow,
        ShowStatusColumn = ShowStatusColumn,
        MasterBar = new MasterBarStyle
        {
            CompletedColor = MasterBar.CompletedColor,
            FinishedColor = MasterBar.FinishedColor,
            FinishedDecoration = MasterBar.FinishedDecoration,
            RemainingColor = MasterBar.RemainingColor,
            BorderColor = MasterBar.BorderColor,
            FinishedBorderColor = MasterBar.FinishedBorderColor,
        },
        SlotBar = new SlotBarStyle
        {
            ProgressGradient = [.. SlotBar.ProgressGradient],
            GradientThresholds = [.. SlotBar.GradientThresholds],
            RemainingColor = SlotBar.RemainingColor,
            NameColor = SlotBar.NameColor,
            NameMaxWidth = SlotBar.NameMaxWidth,
        },
        Indeterminate = new IndeterminateStyle
        {
            ActiveColor = Indeterminate.ActiveColor,
            BackgroundColor = Indeterminate.BackgroundColor,
            HighlightWidth = Indeterminate.HighlightWidth,
            Speed = Indeterminate.Speed,
        },
    };

    /// <summary>
    /// Create a clone with inline overrides applied via a configure action.
    /// The original instance is NOT modified.
    ///
    /// <example>
    /// <code>
    /// var uploadOptions = baseOptions.With(o =>
    /// {
    ///     o.PanelHeader = "Upload Progress";
    ///     o.MaxConcurrent = 3;
    ///     o.MasterBar.CompletedColor = "DodgerBlue1";
    /// });
    /// </code>
    /// </example>
    /// </summary>
    public ProgressDisplayOptions With(Action<ProgressDisplayOptions> configure)
    {
        var clone = Clone();
        configure(clone);
        return clone;
    }

    /// <summary>
    /// Load options from an IConfiguration section.
    /// Uses "ProgressDisplay" as the default section name.
    /// </summary>
    public static ProgressDisplayOptions FromConfiguration(
        IConfiguration configuration,
        string sectionName = "ProgressDisplay")
    {
        var options = new ProgressDisplayOptions();
        configuration.GetSection(sectionName).Bind(options);
        return options;
    }

    /// <summary>
    /// Load a named profile from IConfiguration using the pattern:
    /// <c>ProgressDisplay:Profiles:{profileName}</c>
    ///
    /// Named profiles inherit all defaults from the top-level <c>ProgressDisplay</c> section,
    /// then the profile section overrides only the properties it specifies.
    ///
    /// <example>
    /// appsettings.json:
    /// <code>
    /// {
    ///   "ProgressDisplay": {
    ///     "RefreshRateMs": 80,
    ///     "MasterBar": { "CompletedColor": "Green" },
    ///     "Profiles": {
    ///       "Download": { "PanelHeader": "Download Progress", "MaxConcurrent": 5 },
    ///       "Upload":   { "PanelHeader": "Upload Progress",   "MaxConcurrent": 3 },
    ///       "Search":   { "PanelHeader": "Search Results",     "ShowStatusColumn": true }
    ///     }
    ///   }
    /// }
    /// </code>
    ///
    /// Usage:
    /// <code>
    /// var downloadOpts = ProgressDisplayOptions.FromProfile(config, "Download");
    /// var uploadOpts   = ProgressDisplayOptions.FromProfile(config, "Upload");
    /// </code>
    /// </example>
    /// </summary>
    /// <param name="configuration">The configuration root.</param>
    /// <param name="profileName">The profile name under Profiles (e.g., "Download", "Upload").</param>
    /// <param name="sectionName">The top-level section name. Defaults to "ProgressDisplay".</param>
    public static ProgressDisplayOptions FromProfile(
        IConfiguration configuration,
        string profileName,
        string sectionName = "ProgressDisplay")
    {
        // Step 1: Bind the base/default settings
        var options = new ProgressDisplayOptions();
        var baseSection = configuration.GetSection(sectionName);
        baseSection.Bind(options);

        // Step 2: Overlay the named profile on top (only overrides what it specifies)
        var profileSection = baseSection.GetSection($"Profiles:{profileName}");
        if (profileSection.Exists())
        {
            profileSection.Bind(options);
        }

        return options;
    }
}

/// <summary>Styling for the overall/master progress bar.</summary>
public sealed class MasterBarStyle
{
    public string CompletedColor { get; set; } = "Green";
    public string FinishedColor { get; set; } = "Green";
    public string FinishedDecoration { get; set; } = "Bold";
    public string RemainingColor { get; set; } = "Grey37";
    public string BorderColor { get; set; } = "Blue";
    public string FinishedBorderColor { get; set; } = "Green";
}

/// <summary>Styling for individual task slot progress bars.</summary>
public sealed class SlotBarStyle
{
    /// <summary>Colors used at different progress thresholds, paired with GradientThresholds.</summary>
    public string[] ProgressGradient { get; set; } = ["SteelBlue", "DodgerBlue1", "Cyan1", "Green"];

    /// <summary>Percentage thresholds where gradient colors change. Must match ProgressGradient length.</summary>
    public int[] GradientThresholds { get; set; } = [0, 25, 50, 90];

    public string RemainingColor { get; set; } = "Grey23";
    public string NameColor { get; set; } = "Cyan";
    public int NameMaxWidth { get; set; } = 33;
}

/// <summary>Styling for indeterminate (unknown duration) progress bars.</summary>
public sealed class IndeterminateStyle
{
    public string ActiveColor { get; set; } = "DodgerBlue1";
    public string BackgroundColor { get; set; } = "Grey23";
    public int HighlightWidth { get; set; } = 4;
    public double Speed { get; set; } = 1.0;
}
