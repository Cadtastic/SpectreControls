using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using SpectreControls.Progress.Configuration;

namespace SpectreControls.Progress.DependencyInjection;

/// <summary>
/// Fluent builder returned by <see cref="ServiceCollectionExtensions.AddSpectreProgress()"/>
/// for chaining additional configuration.
/// </summary>
public sealed class SpectreProgressBuilder
{
    private readonly IServiceCollection _services;

    internal SpectreProgressBuilder(IServiceCollection services) => _services = services;

    /// <summary>
    /// Configure a named profile via code-behind.
    /// Can be combined with configuration-file binding — code-behind runs after config binding.
    ///
    /// <example>
    /// <code>
    /// services.AddSpectreProgress(config.GetSection("ProgressDisplay"), profiles: ["Download"])
    ///     .ConfigureProfile("Download", o => o.PanelHeader = "Downloading Packages...")
    ///     .ConfigureProfile("Upload", o =>
    ///     {
    ///         o.MaxConcurrent = 3;
    ///         o.PanelHeader = "Uploading Reports";
    ///         o.MasterBar.CompletedColor = "DodgerBlue1";
    ///     });
    /// </code>
    /// </example>
    /// </summary>
    public SpectreProgressBuilder ConfigureProfile(string profileName, Action<ProgressDisplayOptions> configure)
    {
        _services.Configure(profileName, configure);
        return this;
    }

    /// <summary>
    /// Configure the default (unnamed) options via code-behind.
    /// Runs after any configuration-file binding.
    /// </summary>
    public SpectreProgressBuilder ConfigureDefaults(Action<ProgressDisplayOptions> configure)
    {
        _services.Configure(configure);
        return this;
    }

    /// <summary>
    /// Register a custom <see cref="IAnsiConsole"/> instance instead of the default.
    /// </summary>
    public SpectreProgressBuilder UseConsole(IAnsiConsole console)
    {
        // Remove any existing registration and replace
        var descriptor = _services.FirstOrDefault(d => d.ServiceType == typeof(IAnsiConsole));
        if (descriptor != null) _services.Remove(descriptor);
        _services.AddSingleton(console);
        return this;
    }

    /// <summary>Access the underlying service collection for further configuration.</summary>
    public IServiceCollection Services => _services;
}
