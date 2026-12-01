using Microsoft.Extensions.Options;
using Spectre.Console;
using SpectreControls.Progress.Configuration;

namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Default implementation of <see cref="ITaskRunnerFactory"/>.
///
/// Uses <see cref="IOptionsMonitor{TOptions}"/> to resolve named options,
/// which supports:
/// - Hot-reload from appsettings.json changes
/// - Named options for different profiles (Download, Upload, Search, etc.)
/// - Post-configure actions for cross-cutting defaults
/// </summary>
internal sealed class TaskRunnerFactory(IAnsiConsole console, IOptionsMonitor<ProgressDisplayOptions> optionsMonitor)
    : ITaskRunnerFactory
{
    /// <inheritdoc />
    public ConcurrentTaskRunner Create()
    {
        var options = optionsMonitor.CurrentValue;
        return new ConcurrentTaskRunner(console, options);
    }

    /// <inheritdoc />
    public ConcurrentTaskRunner Create(string profileName)
    {
        var options = optionsMonitor.Get(profileName);
        return new ConcurrentTaskRunner(console, options);
    }

    /// <inheritdoc />
    public ConcurrentTaskRunner Create(string profileName, Action<ProgressDisplayOptions> configure)
    {
        // Clone so overrides don't pollute the cached options instance
        var options = optionsMonitor.Get(profileName).Clone();
        configure(options);
        return new ConcurrentTaskRunner(console, options);
    }
}
