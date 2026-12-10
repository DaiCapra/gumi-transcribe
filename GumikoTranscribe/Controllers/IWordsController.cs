namespace GumikoTranscribe.Controllers;

/// <param name="Heard">The words the model writes, such as "get hub".</param>
/// <param name="Written">What to write instead, such as "GitHub".</param>
public sealed record WordReplacement(string Heard, string Written);

/// <param name="Wrote">The transcript as the model wrote it.</param>
/// <param name="Meant">The sentence as it should have been.</param>
public sealed record SentenceCorrection(string Wrote, string Meant);

/// <param name="Vocabulary">Terms the model should spell this way, most important first.</param>
/// <param name="Replacements">Phrases to swap in each transcript, in order.</param>
/// <param name="Corrections">Sentences the model got wrong, newest first.</param>
public sealed record WordsState(
    IReadOnlyList<string> Vocabulary,
    IReadOnlyList<WordReplacement> Replacements,
    IReadOnlyList<SentenceCorrection> Corrections);

/// <summary>The user's own words, which help the model spell names and terms. Disk work runs off the caller's thread.</summary>
public interface IWordsController
{
    /// <summary>A sentence was added from elsewhere, such as the history. May be raised on any thread.</summary>
    event Action? CorrectionAdded;

    Task<WordsState> GetAsync();

    /// <summary>
    /// Saves the terms, trimmed, without blanks or repeats, and the replacements, trimmed, leaving out those without
    /// heard words. The next clip uses them.
    /// </summary>
    Task SaveAsync(IEnumerable<string> vocabulary, IEnumerable<WordReplacement> replacements);

    /// <summary>
    /// Saves the corrected sentences, trimmed, leaving out those where either side is blank. They don't change
    /// transcripts yet: they are kept to test and teach a later step that corrects the text.
    /// </summary>
    Task SaveCorrectionsAsync(IEnumerable<SentenceCorrection> corrections);

    /// <summary>Adds a transcript as the newest corrected sentence, with both sides as it was written, to fix by hand.</summary>
    Task AddCorrectionAsync(string transcript);
}
