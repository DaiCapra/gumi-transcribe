namespace GumiTranscribe.Presentation;

public static class FuzzyMatch
{
    /// <summary>
    /// True when every word of the query appears in the text with its letters in order,
    /// not necessarily next to each other ("lgtrb" matches "Large v3 Turbo"). Case is ignored.
    /// </summary>
    public static bool Matches(string? query, string text)
    {
        var words = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return words.All(word => IsSubsequence(word, text));
    }

    private static bool IsSubsequence(string word, string text)
    {
        var next = 0;
        foreach (var letter in text)
        {
            if (char.ToUpperInvariant(letter) == char.ToUpperInvariant(word[next]) && ++next == word.Length)
            {
                return true;
            }
        }

        return false;
    }
}
