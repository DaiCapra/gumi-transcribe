using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

public sealed class HistoryStore(AppPaths paths) : IHistoryStore
{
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
        try
        {
            return JsonFile.Read<List<HistoryEntry>>(_paths.HistoryFile) ?? [];
        }
        catch (JsonException)
        {
            // Kept aside rather than overwritten by the next save, so nothing is lost.
            File.Move(_paths.HistoryFile, _paths.HistoryFile + ".unreadable", overwrite: true);
            return [];
        }
    }

    private void Write() => JsonFile.Write(_paths.HistoryFile, _cached);
}
