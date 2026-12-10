using System.Runtime.InteropServices;
using System.Windows.Input;

namespace GumiTranscribe.Controllers;

[Flags]
public enum ShortcutModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key combination as Presentation sees it: what it looks like, and whether it can be used.</summary>
/// <param name="VirtualKey">The Windows virtual-key code of the main key.</param>
public sealed record Shortcut(ShortcutModifiers Modifiers, int VirtualKey)
{
    /// <summary>For example "Ctrl+Alt+Space". A virtual key of 0 shows as "…", for a combination still being typed.</summary>
    public string Display =>
        string.Join("+", ModifierNames().Append(KeyName(VirtualKey)));

    /// <summary>Why this combination can't be used, or null when it can.</summary>
    public string? Problem
    {
        get
        {
            if (VirtualKey is <= 0 or > 0xFE || IsModifierKey(VirtualKey))
            {
                return "Press a key, alone or with modifiers, for example < or Ctrl+Alt+Space.";
            }

            return null;
        }
    }

    public bool IsValid => Problem is null;

    /// <summary>True for Shift, Ctrl, Alt and Win, on either side.</summary>
    public static bool IsModifierKey(int virtualKey) =>
        virtualKey is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    private IEnumerable<string> ModifierNames()
    {
        if (Modifiers.HasFlag(ShortcutModifiers.Ctrl))
        {
            yield return "Ctrl";
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Alt))
        {
            yield return "Alt";
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Shift))
        {
            yield return "Shift";
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Win))
        {
            yield return "Win";
        }
    }

    private static string KeyName(int virtualKey)
    {
        var key = KeyInterop.KeyFromVirtualKey(virtualKey);

        return key switch
        {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => $"Num {key - Key.NumPad0}",
            Key.Return => "Enter",
            Key.Back => "Backspace",
            Key.Capital => "Caps Lock",
            Key.Escape => "Esc",
            Key.Prior => "Page Up",
            Key.Next => "Page Down",
            Key.Snapshot => "Print Screen",
            Key.Scroll => "Scroll Lock",
            _ when key.ToString().StartsWith("Oem", StringComparison.Ordinal) => CharacterOf(virtualKey) ?? key.ToString(),
            Key.None when virtualKey == 0 => "…",
            Key.None => $"Key {virtualKey}",
            _ => key.ToString(),
        };
    }

    /// <summary>The character a punctuation key types on the current layout, such as "-" or "§".</summary>
    private static string? CharacterOf(int virtualKey)
    {
        var character = MapVirtualKey((uint)virtualKey, 2) & 0x7FFF; // MAPVK_VK_TO_CHAR; the top bit marks a dead key.

        return character == 0 ? null : ((char)character).ToString().ToUpperInvariant();
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}
