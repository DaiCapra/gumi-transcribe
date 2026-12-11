using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>Saves the user's words. The log gets only how many there are, never the words, which can be private.</summary>
public sealed class WordsController(ISettingsStore settings, ICorrectionsStore corrections, IAppLog log) : IWordsController
{
    // One correction change at a time, so adding from the history can't lose an edit saved at the same moment.
    private readonly SemaphoreSlim _correctionsGate = new(1, 1);

    public event Action? CorrectionAdded;

    public Task<WordsState> GetAsync() => Task.Run(() =>
    {
        var current = settings.Load();

        return new WordsState(
            current.Vocabulary,
            current.Replacements.Select(replacement => new WordReplacement(replacement.Heard, replacement.Written)).ToList(),
            corrections.List().Select(correction => new SentenceCorrection(correction.Wrote, correction.Meant)).ToList());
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

    public async Task SaveCorrectionsAsync(IEnumerable<SentenceCorrection> sentences)
    {
        var cleaned = sentences
            .Select(sentence => new Correction(sentence.Wrote.Trim(), sentence.Meant.Trim()))
            .Where(correction => correction.Wrote.Length > 0 && correction.Meant.Length > 0)
            .ToList();

        await ChangeCorrectionsAsync(_ => cleaned);
        log.Write($"Saved {cleaned.Count} corrected sentences");
    }

    public async Task AddCorrectionAsync(string transcript)
    {
        var text = transcript.Trim();

        if (text.Length == 0)
        {
            return;
        }

        await ChangeCorrectionsAsync(current => [new Correction(text, text), .. current]);
        log.Write("Added a sentence to correct");
        CorrectionAdded?.Invoke();
    }

    private async Task ChangeCorrectionsAsync(Func<IReadOnlyList<Correction>, IReadOnlyList<Correction>> change)
    {
        await _correctionsGate.WaitAsync();

        try
        {
            await Task.Run(() => corrections.Save(change(corrections.List())));
        }
        finally
        {
            _correctionsGate.Release();
        }
    }
}
