using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Data;

public class HistoryStoreTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
    private readonly HistoryStore _store;

    public HistoryStoreTests()
    {
        _store = new HistoryStore(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_paths.Root))
        {
            Directory.Delete(_paths.Root, recursive: true);
        }
    }

    [Fact]
    public void Saves_Newest_First()
    {
        _store.Add(Entry("a"));
        _store.Add(Entry("b"));

        Assert.Equal(["b", "a"], new HistoryStore(_paths).List().Select(e => e.Id));
    }

    [Fact]
    public void Keeps_Every_Field()
    {
        var entry = Entry("a");
        _store.Add(entry);

        Assert.Equal(entry, new HistoryStore(_paths).List().Single());
    }

    [Fact]
    public void Deletes_Entry()
    {
        _store.Add(Entry("a"));
        _store.Add(Entry("b"));

        _store.Delete("a");

        Assert.Equal(["b"], new HistoryStore(_paths).List().Select(e => e.Id));
    }

    [Fact]
    public void Clears_Folder()
    {
        _store.Add(Entry("a"));

        _store.Clear();

        Assert.Empty(_store.List());
        Assert.False(Directory.Exists(_paths.HistoryFolder));
    }

    [Fact]
    public void Writes_Nothing_Until_Added()
    {
        Assert.Empty(_store.List());
        Assert.False(Directory.Exists(_paths.HistoryFolder));
    }

    [Fact]
    public void Keeps_Unreadable_File_Aside()
    {
        Directory.CreateDirectory(_paths.HistoryFolder);
        File.WriteAllText(_paths.HistoryFile, "not json");

        Assert.Empty(_store.List());
        Assert.True(File.Exists(_paths.HistoryFile + ".unreadable"));
    }

    private static HistoryEntry Entry(string id) => new(
        id,
        $"Text {id}",
        new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.FromHours(1)),
        TimeSpan.FromSeconds(3.5),
        "tiny",
        "Tiny",
        TimeSpan.FromSeconds(0.4),
        UsedGpu: true);
}
