namespace GumikoTranscribe.Controllers;

/// <summary>The combination held to record. Disk work runs off the caller's thread.</summary>
public interface IHotKeyController
{
    /// <summary>Raised after the combination changes. May be raised on any thread.</summary>
    event EventHandler? Changed;

    Shortcut Default { get; }

    Task<Shortcut> GetCurrentAsync();

    /// <summary>Saves and starts using a combination. Returns false and changes nothing when it is not valid.</summary>
    Task<bool> TrySetAsync(Shortcut shortcut);

    /// <summary>True when the hotkey's key press is kept from other apps.</summary>
    Task<bool> GetConsumeAsync();

    Task SetConsumeAsync(bool consume);

    /// <summary>Stops the hotkey from recording, for example while a shortcut box has focus.</summary>
    void Pause();

    void Resume();
}
