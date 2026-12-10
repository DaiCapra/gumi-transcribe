namespace GumikoTranscribe.Data;

public sealed class AppLog(TimeProvider? time = null) : IAppLog
{
    /// <summary>Older entries are dropped past this, so memory stays bounded however long the app runs.</summary>
    public const int Capacity = 5000;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly object _lock = new();
    private readonly Queue<LogEntry> _entries = new();
    private long _lastNumber;

    public event Action<LogEntry>? Added;

    public void Write(string message)
    {
        LogEntry entry;
        lock (_lock)
        {
            entry = new LogEntry(++_lastNumber, _time.GetLocalNow(), message);
            _entries.Enqueue(entry);

            if (_entries.Count > Capacity)
            {
                _entries.Dequeue();
            }
        }

        Added?.Invoke(entry);
    }

    public IReadOnlyList<LogEntry> GetEntries()
    {
        lock (_lock)
        {
            return _entries.ToArray();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
        }
    }
}
