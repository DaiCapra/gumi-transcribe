using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

public sealed class HistoryStore(AppPaths paths) : IHistoryStore
{
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    private readonly AppPaths _paths = paths;
    private readonly object _lock = new();

    // Oldest first, as in the file, so a new entry is appended.
    private List<HistoryEntry>? _cached;

    public IReadOnlyList<HistoryEntry> List()
    {
        lock (_lock)
        {
            return Entries().AsEnumerable().Reverse().ToList();
        }
    }

    public void Add(HistoryEntry entry)
    {
        lock (_lock)
        {
            Entries().Add(entry);
            Write();
        }
    }

    public void Delete(string id)
    {
        lock (_lock)
        {
            if (Entries().RemoveAll(entry => entry.Id == id) > 0)
            {
                Write();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            if (Directory.Exists(_paths.HistoryFolder))
            {
                Directory.Delete(_paths.HistoryFolder, recursive: true);
            }

            _cached = [];
        }
    }

    private List<HistoryEntry> Entries() => _cached ??= Read();

    private List<HistoryEntry> Read()
    {
        if (!File.Exists(_paths.HistoryFile))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(_paths.HistoryFile), _options) ?? [];
        }
        catch (JsonException)
        {
            // Kept aside rather than overwritten by the next save, so nothing is lost.
            File.Move(_paths.HistoryFile, _paths.HistoryFile + ".unreadable", overwrite: true);
            return [];
        }
    }

    // Written to a temp file first, so a crash mid-write can't leave a half-written history.
    private void Write()
    {
        Directory.CreateDirectory(_paths.HistoryFolder);
        var temp = _paths.HistoryFile + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_cached, _options));
        File.Move(temp, _paths.HistoryFile, overwrite: true);
    }
}
