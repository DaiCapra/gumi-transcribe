namespace GumiTranscribe.Data;

/// <summary>
/// Watches the keyboard system-wide for one key combination and reports when it goes down and up,
/// so it can be held. The main key's auto-repeat is always swallowed; the key itself only when the
/// combination says to consume it.
/// </summary>
public interface IKeyboardHook
{
    /// <summary>The combination went down. Raised once per hold, on the thread that called <see cref="Install"/>.</summary>
    event Action? Pressed;

    /// <summary>The held combination was let go. Raised on the thread that called <see cref="Install"/>.</summary>
    event Action? Released;

    /// <summary>Starts watching. Call from a thread with a message loop, such as the UI thread. Safe to call twice.</summary>
    void Install();

    void SetCombo(HotKey combo);

    /// <summary>Stops reacting until <see cref="Resume"/>, for example while a shortcut box is recording keys. Ends a hold in progress.</summary>
    void Pause();

    void Resume();
}
