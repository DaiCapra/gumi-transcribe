namespace GumikoTranscribe.Data;

/// <summary>New versions of the app, from its GitHub releases.</summary>
public interface IAppUpdater
{
    /// <summary>False when the app runs from a build folder rather than an installed copy; it cannot update then.</summary>
    bool IsInstalled { get; }

    /// <summary>The installed version, or the build's own version when not installed.</summary>
    string CurrentVersion { get; }

    /// <summary>The newest released version, or null when this one is the newest.</summary>
    Task<string?> CheckAsync();

    /// <summary>Downloads the version <see cref="CheckAsync"/> found, reporting percent done from any thread.</summary>
    Task DownloadAsync(Action<int> progress);

    /// <summary>Starts the updater, which waits for the app to exit, installs the download and starts the app again.</summary>
    void InstallOnExit();
}
