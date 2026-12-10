namespace GumikoTranscribe.Data;

/// <summary>One saved transcript.</summary>
public sealed record HistoryEntry(
    string Id,
    string Text,
    DateTimeOffset RecordedAt,
    TimeSpan Duration,
    string ModelId,
    string ModelName,
    TimeSpan ProcessingTime,
    bool UsedGpu);

/// <summary>
/// Saved transcripts, kept in history\history.json in the data folder. Changes are written a moment later,
/// and when the app closes. Safe to call from any thread.
/// </summary>
public interface IHistoryStore
{
    /// <summary>The saved transcripts, newest first.</summary>
    IReadOnlyList<HistoryEntry> List();

    /// <summary>Saves the entry, then drops the oldest ones past <paramref name="limit"/>; 0 keeps them all.</summary>
    void Add(HistoryEntry entry, int limit);

    void Delete(string id);

    /// <summary>Deletes the history folder and everything in it.</summary>
    void Clear();
}
