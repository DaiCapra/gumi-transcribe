namespace GumikoTranscribe.Controllers;

public enum UpdateStatus
{
    UpToDate,
    Available,
    Downloading,
    Failed,
}

/// <param name="Version">The new version, when there is one.</param>
/// <param name="Percent">How much of it is downloaded.</param>
/// <summary>What one check for a new version found.</summary>
public enum UpdateCheck
{
    UpToDate,
    Available,
    Failed,

    /// <summary>Only a copy installed with the setup can update, so it didn't look.</summary>
    NotInstalled,

    /// <summary>An update is downloading, so it didn't look.</summary>
    Busy,
}

public sealed record UpdateState(UpdateStatus Status, string? Version = null, int Percent = 0);

public interface IUpdateController
{
    /// <summary>The installed version, or the build's own version when not installed.</summary>
    string CurrentVersion { get; }

    UpdateState State { get; }

    /// <summary>Raised when <see cref="State"/> changes. May be raised on any thread.</summary>
    event Action? Changed;

    /// <summary>Checks now, in the background, and again every few hours until the app exits.</summary>
    void StartChecking();

    /// <summary>Whether this copy can update itself: only one installed with the setup can.</summary>
    bool CanUpdate { get; }

    /// <summary>Looks for a new version on GitHub. Failures are logged and reported, not thrown.</summary>
    Task<UpdateCheck> CheckAsync();

    /// <summary>
    /// Downloads the new version and starts the updater. Returns true when the app should now exit,
    /// so the updater can install it and start the app again.
    /// </summary>
    Task<bool> UpdateAsync();
}
