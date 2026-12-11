namespace GumikoTranscribe.Data;

/// <summary>How the text before the caret was read, or why it wasn't.</summary>
public enum TextSource
{
    /// <summary>The focused control exposes nothing readable, or reading it failed.</summary>
    None,

    /// <summary>A password box, which is never read.</summary>
    Password,

    /// <summary>UI Automation's text pattern, from the caret back.</summary>
    Caret,

    /// <summary>UI Automation's text pattern, from the start of the selection back, for apps with no caret range.</summary>
    Selection,

    /// <summary>The control's whole value, with no caret, so the text is its end rather than what is before the caret.</summary>
    Value,
}

/// <summary>What the user was typing into when a clip started.</summary>
/// <param name="TextBeforeCaret">Null when it couldn't be read; see <paramref name="Source"/>.</param>
/// <param name="Element">What the focused element is, for trying the reader out: its type, class and whether it can be edited.</param>
public sealed record TextContext(string ProcessName, string WindowTitle, string? TextBeforeCaret, TextSource Source, string? Element = null);

/// <summary>Reads the app and the text around the caret in the window in front.</summary>
public interface IFocusedText
{
    /// <summary>
    /// Reads the focused control of <paramref name="target"/>, keeping at most <paramref name="maxChars"/>
    /// characters before the caret. Null when the window is gone. Blocks while the app answers, so call it
    /// off the UI thread.
    /// </summary>
    TextContext? Read(PasteTarget target, int maxChars);
}
