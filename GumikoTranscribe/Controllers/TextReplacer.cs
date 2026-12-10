using System.Text.RegularExpressions;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>Applies the user's replacements to a transcript.</summary>
public static class TextReplacer
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Swaps each replacement's heard words for its written ones, in order. Only whole words match, in any case, and
    /// the spaces between them may differ, so "get hub" also matches "Get  Hub," but not "together hubs".
    /// </summary>
    public static string Apply(string text, IReadOnlyList<Replacement> replacements)
    {
        foreach (var replacement in replacements)
        {
            var words = replacement.Heard.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
            {
                continue;
            }

            var pattern = $@"(?<![\p{{L}}\p{{N}}]){string.Join(@"\s+", words.Select(Regex.Escape))}(?![\p{{L}}\p{{N}}])";

            try
            {
                text = Regex.Replace(text, pattern, _ => replacement.Written, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _timeout);
            }
            catch (RegexMatchTimeoutException)
            {
                // Leaves the text as it was for this one.
            }
        }

        return text;
    }
}
