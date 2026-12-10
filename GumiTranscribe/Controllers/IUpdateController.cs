namespace GumiTranscribe.Controllers;

public enum UpdateStatus
{
    UpToDate,
    Available,
    Downloading,
    Failed,
}

/// <param name="Version">The new version, when there is one.</param>
/// <param name="Percent">How much of it is downloaded.</param>
public sealed record UpdateState(UpdateStatus Status, string? Version = null, int Percent = 0);

public interface IUpdateController
{
    /// <summary>The installed version, or null when the app was not installed with its setup.</summary>
    string? CurrentVersion { get; }

    UpdateState State { get; }

    /// <summary>Raised when <see cref="State"/> changes. May be raised on any thread.</summary>
    event Action? Changed;

    /// <summary>Checks now, in the background, and again every few hours until the app exits.</summary>
    void StartChecking();

    /// <summary>Looks for a new version on GitHub. Failures are logged, not thrown.</summary>
    Task CheckAsync();

    /// <summary>
    /// Downloads the new version and starts the updater. Returns true when the app should now exit,
    /// so the updater can install it and start the app again.
    /// </summary>
    Task<bool> UpdateAsync();
}
