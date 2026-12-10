namespace GumikoTranscribe.Data;

/// <summary>The window that was in front when a clip started, so the text can go back there.</summary>
public readonly record struct PasteTarget(nint Window);

/// <summary>Types text into whichever app has the keyboard focus.</summary>
public interface ITextPaster
{
    /// <summary>The window in front right now. Cheap; call it when recording starts.</summary>
    PasteTarget CaptureTarget();

    /// <summary>
    /// Puts the text on the clipboard and presses Ctrl+V. The text stays on the clipboard afterwards.
    /// Blocks for a moment, so call it off the UI thread.
    /// </summary>
    /// <param name="target">
    /// Brought back to the front first when another window took over, and that window is put back in front
    /// after pasting. When the target was closed or minimized, or is null, the text goes to whatever is in front.
    /// </param>
    /// <exception cref="System.ComponentModel.Win32Exception">Another app kept the clipboard locked.</exception>
    void Paste(string text, PasteTarget? target = null);
}
