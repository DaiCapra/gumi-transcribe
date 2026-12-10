using System.Reflection;
using Velopack;
using Velopack.Sources;

namespace GumikoTranscribe.Data;

/// <summary>Updates through Velopack, which reads the releases.win.json the release workflow attaches to each GitHub release.</summary>
public sealed class AppUpdater : IAppUpdater
{
    private const string RepoUrl = "https://github.com/DaiCapra/gumiko-transcribe";

    private readonly UpdateManager _manager = new(new GithubSource(RepoUrl, accessToken: null, prerelease: false));
    private UpdateInfo? _update;
    private UpdateInfo? _downloaded;

    public bool IsInstalled => _manager.IsInstalled;

    public string CurrentVersion => _manager.CurrentVersion?.ToString() ?? BuildVersion();

    public async Task<string?> CheckAsync()
    {
        _update = await _manager.CheckForUpdatesAsync();

        return _update?.TargetFullRelease.Version.ToString();
    }

    public async Task DownloadAsync(Action<int> progress)
    {
        // Kept apart from _update, which a later check may replace with a newer version not yet downloaded.
        var update = _update ?? throw new InvalidOperationException("Check for an update before downloading it.");

        await _manager.DownloadUpdatesAsync(update, progress);
        _downloaded = update;
    }

    /// <summary>The version the release workflow builds with, without the commit hash the SDK appends after a '+'.</summary>
    private static string BuildVersion() =>
        typeof(AppUpdater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "";

    public void InstallOnExit() =>
        _manager.WaitExitThenApplyUpdates(_downloaded?.TargetFullRelease, silent: false, restart: true);
}
