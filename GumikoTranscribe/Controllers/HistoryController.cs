using System.IO;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class HistoryController : IHistoryController
{
    private readonly IHistoryStore _store;
    private readonly ISettingsStore _settings;
    private readonly IAppLog _log;

    public HistoryController(IHistoryStore store, ISettingsStore settings, IDictationController dictation, IAppLog log)
    {
        _store = store;
        _settings = settings;
        _log = log;

        dictation.Transcribed += OnTranscribed;
    }

    public event Action? Changed;

    public Task<HistoryState> GetAsync() => Task.Run(() =>
    {
        var settings = _settings.Load();
        return new HistoryState(
            settings.HistoryEnabled,
            settings.HistoryLimit,
            _store.List().Select(entry => new SavedTranscript(entry.Id, ToTranscript(entry))).ToList());
    });

    public Task SetEnabledAsync(bool enabled) => Run(() => _settings.Update(settings => settings with { HistoryEnabled = enabled }));

    public Task SetLimitAsync(int limit) =>
        Run(() => _settings.Update(settings => settings with { HistoryLimit = Math.Max(0, limit) }));

    public Task DeleteAsync(string id) => Run(() => _store.Delete(id));

    public Task ClearAsync() => Run(_store.Clear);

    private async Task Run(Action action)
    {
        await Task.Run(action);
        Changed?.Invoke();
    }

    private void OnTranscribed(Transcript transcript)
    {
        var settings = _settings.Load();
        if (!settings.HistoryEnabled)
        {
            return;
        }

        try
        {
            _store.Add(new HistoryEntry(
                Guid.NewGuid().ToString("N"),
                transcript.Text,
                transcript.RecordedAt,
                transcript.Duration,
                transcript.ModelId,
                transcript.ModelName,
                transcript.ProcessingTime,
                transcript.UsedGpu),
                settings.HistoryLimit);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The message names the file, never the transcript.
            _log.Write($"Couldn't save to history: {ex.Message}");
            return;
        }

        Changed?.Invoke();
    }

    private static Transcript ToTranscript(HistoryEntry entry) => new(
        entry.Text,
        entry.RecordedAt,
        entry.Duration,
        entry.ModelId,
        entry.ModelName,
        entry.ProcessingTime,
        entry.UsedGpu);
}
