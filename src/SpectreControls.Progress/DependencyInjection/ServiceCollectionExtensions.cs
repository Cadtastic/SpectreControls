using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Spectre.Console;
using SpectreControls.Progress.Configuration;
using SpectreControls.Progress.TaskRunner;

namespace SpectreControls.Progress.DependencyInjection;

/// <summary>
/// Extension methods for registering SpectreControls.Progress services in an
/// <see cref="IServiceCollection"/>.
///
/// <example>
/// Minimal setup with defaults:
/// <code>
/// services.AddSpectreProgress();
/// </code>
///
/// Bind from appsettings.json with named profiles:
/// <code>
/// services.AddSpectreProgress(config.GetSection("ProgressDisplay"), profiles: ["Download", "Upload", "Search"]);
/// </code>
///
/// Code-behind only (no config file):
/// <code>
/// services.AddSpectreProgress(options =>
/// {
///     options.MaxConcurrent = 10;
///     options.PanelHeader = "Processing";
/// });
/// </code>
///
/// Named profiles via code-behind:
/// <code>
/// services.AddSpectreProgress()
///     .ConfigureProfile("Download", o => { o.MaxConcurrent = 5; o.PanelHeader = "Downloads"; })
///     .ConfigureProfile("Upload",   o => { o.MaxConcurrent = 3; o.PanelHeader = "Uploads"; });
/// </code>
///
/// Configuration + code-behind overrides:
/// <code>
/// services.AddSpectreProgress(config.GetSection("ProgressDisplay"), profiles: ["Download", "Upload"])
///     .ConfigureProfile("Download", o => o.PanelHeader = "Downloading Packages...");
/// </code>
/// </example>
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Register SpectreControls.Progress services with default options.
    /// </summary>
    public static SpectreProgressBuilder AddSpectreProgress(this IServiceCollection services)
    {
        RegisterCoreServices(services);
        return new SpectreProgressBuilder(services);
    }

    /// <summary>
    /// Register SpectreControls.Progress with a code-behind configure action for the default (unnamed) options.
    /// </summary>
    public static SpectreProgressBuilder AddSpectreProgress(
        this IServiceCollection services,
        Action<ProgressDisplayOptions> configure)
    {
        RegisterCoreServices(services);
        services.Configure(configure);
        return new SpectreProgressBuilder(services);
    }

    /// <summary>
    /// Register SpectreControls.Progress bound to an IConfiguration section (e.g., "ProgressDisplay").
    /// Optionally register named profiles found under "Profiles:{name}" in that section.
    ///
    /// <example>
    /// appsettings.json:
    /// <code>
    /// {
    ///   "ProgressDisplay": {
    ///     "RefreshRateMs": 80,
    ///     "MasterBar": { "CompletedColor": "Green" },
    ///     "Profiles": {
    ///       "Download": { "MaxConcurrent": 5, "PanelHeader": "Downloads" },
    ///       "Upload":   { "MaxConcurrent": 3, "PanelHeader": "Uploads" }
    ///     }
    ///   }
    /// }
    /// </code>
    ///
    /// Registration:
    /// <code>
    /// services.AddSpectreProgress(
    ///     config.GetSection("ProgressDisplay"),
    ///     profiles: ["Download", "Upload"]);
    /// </code>
    /// </example>
    /// </summary>
    public static SpectreProgressBuilder AddSpectreProgress(
        this IServiceCollection services,
        IConfigurationSection section,
        params string[] profiles)
    {
        RegisterCoreServices(services);

        // Bind the default (unnamed) options from the section root
        services.Configure<ProgressDisplayOptions>(section);

        // For each named profile: bind the base section first, then overlay the profile section.
        // This gives inheritance: profiles inherit all base defaults, then override selectively.
        foreach (var profileName in profiles)
        {
            var profileSection = section.GetSection($"Profiles:{profileName}");

            // Step 1: Bind the base section as the starting point for this named option
            services.Configure<ProgressDisplayOptions>(profileName, section);

            // Step 2: Overlay the profile-specific settings on top
            if (profileSection.Exists())
            {
                services.Configure<ProgressDisplayOptions>(profileName, profileSection);
            }
        }

        return new SpectreProgressBuilder(services);
    }

    private static void RegisterCoreServices(IServiceCollection services)
    {
        // IAnsiConsole — default to AnsiConsole.Console if not already registered
        services.TryAddSingleton<IAnsiConsole>(AnsiConsole.Console);

        // Factory
        services.TryAddSingleton<ITaskRunnerFactory, TaskRunnerFactory>();

        // Also register ConcurrentTaskRunner directly for simple cases (uses default options)
        services.TryAddTransient(sp =>
        {
            var factory = sp.GetRequiredService<ITaskRunnerFactory>();
            return factory.Create();
        });
    }
}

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
