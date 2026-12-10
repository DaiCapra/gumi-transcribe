using System.IO;

namespace GumikoTranscribe.Data;

/// <summary>
/// Keeps the history in memory and writes it out a short while after a change, so a burst of changes
/// is one write. Disposing writes anything still pending, which the app does when it closes.
/// The file is encrypted for the current Windows user, since transcripts can hold anything the user said.
/// </summary>
public sealed class HistoryStore : IHistoryStore, IDisposable
{
    private static readonly TimeSpan _defaultSaveDelay = TimeSpan.FromSeconds(2);

    private readonly AppPaths _paths;
    private readonly IAppLog _log;
    private readonly TimeSpan _saveDelay;
    private readonly Timer _saveTimer;
    private readonly object _lock = new();

    // Oldest first, as in the file, so a new entry is appended.
    private List<HistoryEntry>? _cached;
    private bool _dirty;
    private bool _saveScheduled;
    private bool _disposed;

    /// <param name="saveDelay">How long after a change to write the file; two seconds when null.</param>
    public HistoryStore(AppPaths paths, IAppLog log, TimeSpan? saveDelay = null)
    {
        _paths = paths;
        _log = log;
        _saveDelay = saveDelay ?? _defaultSaveDelay;
        _saveTimer = new Timer(_ => Flush());
    }

    public IReadOnlyList<HistoryEntry> List()
    {
        lock (_lock)
        {
            return Entries().AsEnumerable().Reverse().ToList();
        }
    }

    public void Add(HistoryEntry entry, int limit)
    {
        lock (_lock)
        {
            var entries = Entries();
            entries.Add(entry);

            if (limit > 0 && entries.Count > limit)
            {
                entries.RemoveRange(0, entries.Count - limit);
            }

            ScheduleSave();
        }
    }

    public void Delete(string id)
    {
        lock (_lock)
        {
            if (Entries().RemoveAll(entry => entry.Id == id) > 0)
            {
                ScheduleSave();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            JsonFile.Retry(() =>
            {
                if (Directory.Exists(_paths.HistoryFolder))
                {
                    Directory.Delete(_paths.HistoryFolder, recursive: true);
                }
            });

            // A pending save would bring the folder back.
            _dirty = false;
            _cached = [];
        }
    }

    /// <summary>Writes the file now if there are unsaved changes.</summary>
    public void Flush()
    {
        lock (_lock)
        {
            _saveScheduled = false;
            if (!_dirty)
            {
                return;
            }

            try
            {
                JsonFile.Write(_paths.HistoryFile, _cached, encrypted: true);
                JsonFile.Retry(() => File.Delete(_paths.PlainHistoryFile));
                _dirty = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Runs on a timer thread, where a throw would end the process. The changes stay
                // pending and go out with the next save. The message names the file, never a transcript.
                _log.Write($"Couldn't save history: {ex.Message}");
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _saveTimer.Dispose();
        }

        Flush();
    }

    // Called under the lock. The first change starts the countdown and later ones ride along,
    // so steady changes still get written every few seconds.
    private void ScheduleSave()
    {
        _dirty = true;
        if (!_saveScheduled && !_disposed)
        {
            _saveScheduled = true;
            _saveTimer.Change(_saveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private List<HistoryEntry> Entries() => _cached ??= Read();

    // A file that stays locked throws and nothing is cached, so the next call tries again and no save can
    // replace the real history with an empty one.
    private List<HistoryEntry> Read()
    {
        if (File.Exists(_paths.HistoryFile) || !File.Exists(_paths.PlainHistoryFile))
        {
            return JsonFile.ReadOrSetAside<List<HistoryEntry>>(_paths.HistoryFile, () => [], encrypted: true);
        }

        // History from an older version, unencrypted. Saving it soon encrypts it and deletes the plain file.
        var entries = JsonFile.ReadOrSetAside<List<HistoryEntry>>(_paths.PlainHistoryFile, () => []);
        ScheduleSave();

        return entries;
    }
}
