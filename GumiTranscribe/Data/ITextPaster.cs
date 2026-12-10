namespace GumiTranscribe.Data;

/// <summary>Types text into whichever app has the keyboard focus.</summary>
public interface ITextPaster
{
    /// <summary>
    /// Puts the text on the clipboard and presses Ctrl+V. The text stays on the clipboard afterwards.
    /// Blocks for a moment, so call it off the UI thread.
    /// </summary>
    /// <exception cref="System.Runtime.InteropServices.ExternalException">Another app kept the clipboard locked.</exception>
    void Paste(string text);
}
