using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>Saves the user's words. The log gets only how many there are, never the words, which can be private.</summary>
public sealed class WordsController(ISettingsStore settings, IAppLog log) : IWordsController
{
    public Task<WordsState> GetAsync() => Task.Run(() =>
    {
        var current = settings.Load();

        return new WordsState(
            current.Vocabulary,
            current.Replacements.Select(replacement => new WordReplacement(replacement.Heard, replacement.Written)).ToList());
    });

    public Task SaveAsync(IEnumerable<string> vocabulary, IEnumerable<WordReplacement> replacements)
    {
        var terms = vocabulary
            .Select(term => term.Trim())
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var rules = replacements
            .Select(replacement => new Replacement(replacement.Heard.Trim(), replacement.Written.Trim()))
            .Where(replacement => replacement.Heard.Length > 0)
            .ToList();

        return settings.SaveAsync(
            log,
            current => current with { Vocabulary = terms, Replacements = rules },
            $"Saved {terms.Count} words and {rules.Count} replacements");
    }
}
