namespace GumikoTranscribe.Data;

public sealed record LogEntry(long Number, DateTimeOffset Time, string Message);

/// <summary>In-memory log of what the app has done. Safe to call from any thread.</summary>
public interface IAppLog
{
    /// <summary>Raised for each new entry, on the thread that wrote it.</summary>
    event Action<LogEntry>? Added;

    void Write(string message);

    /// <summary>A copy of the kept entries, oldest first.</summary>
    IReadOnlyList<LogEntry> GetEntries();

    void Clear();
}
