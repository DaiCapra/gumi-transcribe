namespace GumikoTranscribe.Presentation.Overlay;

/// <summary>Tells which words of a text that changed were already on screen, so only the others are animated.</summary>
public static class NewWords
{
    /// <summary>
    /// The leading words of <paramref name="after"/> that were shown in <paramref name="before"/>: the longest run
    /// that matches it from its start, wherever that run begins in <paramref name="before"/>, as words may have
    /// been cut from its front.
    /// </summary>
    public static WordMatch Find(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        var best = new WordMatch(0, 0);

        for (var start = 0; start < before.Count && best.Count < after.Count; start++)
        {
            var count = 0;

            while (count < after.Count && start + count < before.Count && before[start + count] == after[count])
            {
                count++;
            }

            if (count > best.Count)
            {
                best = new WordMatch(start, count);
            }
        }

        return best;
    }
}

/// <param name="Start">Where the shared words begin in the text before.</param>
/// <param name="Count">How many words, from the start of the text after, were shown before.</param>
public readonly record struct WordMatch(int Start, int Count);
