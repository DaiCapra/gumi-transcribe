namespace GumikoTranscribe.Data;

/// <summary>
/// Models write markers such as "[BLANK_AUDIO]" or "(music)" instead of words for sounds that aren't speech.
/// </summary>
internal static class SpeechMarkers
{
    /// <summary>True when the segment is only such a marker. Brackets inside speech don't count.</summary>
    public static bool IsMarker(string segment)
    {
        var text = segment.Trim();

        return text.Length >= 2
            && ((text[0] == '[' && text[^1] == ']') || (text[0] == '(' && text[^1] == ')'))
            && text.IndexOfAny([']', ')'], 1) == text.Length - 1;
    }
}
