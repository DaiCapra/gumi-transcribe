namespace GumikoTranscribe.Controllers;

/// <param name="Heard">The words the model writes, such as "get hub".</param>
/// <param name="Written">What to write instead, such as "GitHub".</param>
public sealed record WordReplacement(string Heard, string Written);

/// <param name="Vocabulary">Terms the model should spell this way, most important first.</param>
/// <param name="Replacements">Phrases to swap in each transcript, in order.</param>
public sealed record WordsState(IReadOnlyList<string> Vocabulary, IReadOnlyList<WordReplacement> Replacements);

/// <summary>The user's own words, which help the model spell names and terms. Disk work runs off the caller's thread.</summary>
public interface IWordsController
{
    Task<WordsState> GetAsync();

    /// <summary>
    /// Saves the terms, trimmed, without blanks or repeats, and the replacements, trimmed, leaving out those without
    /// heard words. The next clip uses them.
    /// </summary>
    Task SaveAsync(IEnumerable<string> vocabulary, IEnumerable<WordReplacement> replacements);
}
