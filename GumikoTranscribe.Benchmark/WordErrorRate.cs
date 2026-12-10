using System.Text;

namespace GumikoTranscribe.Benchmark;

/// <summary>Word error rate: substituted, deleted and inserted words as a percent of the reference words.</summary>
public static class WordErrorRate
{
    /// <summary>
    /// Percent over all pairs together, so long clips weigh more than short ones.
    /// Returns 0 when there are no reference words.
    /// </summary>
    public static double Percent(IEnumerable<(string Reference, string Hypothesis)> pairs)
    {
        var errors = 0;
        var words = 0;

        foreach (var (reference, hypothesis) in pairs)
        {
            var referenceWords = Words(reference);
            errors += Distance(referenceWords, Words(hypothesis));
            words += referenceWords.Count;
        }

        return words == 0 ? 0 : 100.0 * errors / words;
    }

    public static double Percent(string reference, string hypothesis) => Percent([(reference, hypothesis)]);

    /// <summary>
    /// Lowercase words with punctuation removed. Apostrophes join ("don't" is "dont"); any other
    /// symbol, such as a hyphen, splits words. Numbers are left as digits, so "10" and "ten" differ.
    /// </summary>
    public static IReadOnlyList<string> Words(string text)
    {
        var builder = new StringBuilder(text.Length);

        foreach (var c in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
            else if (c is not ('\'' or '’'))
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    // Levenshtein distance over words, keeping only two rows.
    private static int Distance(IReadOnlyList<string> reference, IReadOnlyList<string> hypothesis)
    {
        var previous = new int[hypothesis.Count + 1];
        var current = new int[hypothesis.Count + 1];

        for (var j = 0; j <= hypothesis.Count; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= reference.Count; i++)
        {
            current[0] = i;

            for (var j = 1; j <= hypothesis.Count; j++)
            {
                var substitution = previous[j - 1] + (reference[i - 1] == hypothesis[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j] + 1, current[j - 1] + 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[hypothesis.Count];
    }
}
