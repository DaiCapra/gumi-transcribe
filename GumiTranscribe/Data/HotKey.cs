namespace GumiTranscribe.Data;

[Flags]
public enum HotKeyModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key combination as stored in settings. The Controllers layer checks and describes it.</summary>
/// <param name="VirtualKey">The Windows virtual-key code of the main key, such as 0x20 for Space.</param>
/// <param name="Consume">True to keep the main key from other apps; false to let them get it as well.</param>
public sealed record HotKey(HotKeyModifiers Modifiers, int VirtualKey, bool Consume = true)
{
    private const int Space = 0x20;

    /// <summary>Ctrl+Alt+Space. claude-shell already uses Ctrl+Shift+Space.</summary>
    public static HotKey Default { get; } = new(HotKeyModifiers.Ctrl | HotKeyModifiers.Alt, Space);
}
