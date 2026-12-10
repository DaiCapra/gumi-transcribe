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

    /// <summary>
    /// Like <see cref="Matches"/>, but each word of the query must fit inside a single word of the text,
    /// so short queries don't match any long text by picking letters from all over it.
    /// </summary>
    public static bool MatchesWords(string? query, string text)
    {
        var queryWords = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var textWords = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return queryWords.All(word => textWords.Any(textWord => IsSubsequence(word, textWord)));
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
