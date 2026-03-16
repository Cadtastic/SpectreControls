namespace SpectreControls.Progress.TaskRunner;

/// <summary>
/// Factory for creating <see cref="ConcurrentTaskRunner"/> instances from named configuration profiles.
///
/// Register via DI with <c>services.AddSpectreProgress()</c>, then inject this
/// interface wherever you need to create runners:
///
/// <example>
/// <code>
/// public class MyService
/// {
///     private readonly ITaskRunnerFactory _factory;
///     public MyService(ITaskRunnerFactory factory) => _factory = factory;
///
///     public async Task DownloadAsync(IReadOnlyList&lt;TaskItem&gt; tasks)
///     {
///         var runner = _factory.Create("Download");
///         await runner.RunAsync(tasks);
///     }
///
///     public async Task UploadAsync(IReadOnlyList&lt;TaskItem&gt; tasks)
///     {
///         // Named profile + inline override
///         var runner = _factory.Create("Upload", o => o.PanelHeader = "Uploading 47 reports...");
///         await runner.RunAsync(tasks);
///     }
/// }
/// </code>
/// </example>
/// </summary>
public interface ITaskRunnerFactory
{
    /// <summary>Create a runner using the default (unnamed) options.</summary>
    ConcurrentTaskRunner Create();

    /// <summary>Create a runner using a named profile's options.</summary>
    ConcurrentTaskRunner Create(string profileName);

    /// <summary>Create a runner using a named profile with code-behind overrides.</summary>
    ConcurrentTaskRunner Create(string profileName, Action<Configuration.ProgressDisplayOptions> configure);
}
