using System.Text.Json;
using NSubstitute;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class HistoryStoreTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
    private readonly IAppLog _log = Substitute.For<IAppLog>();
    private readonly HistoryStore _store;

    public HistoryStoreTests()
    {
        // Long enough that the timer never fires mid-test; tests write with Flush or Dispose.
        _store = new HistoryStore(_paths, _log, TimeSpan.FromHours(1));
    }

    public void Dispose()
    {
        _store.Dispose();

        if (Directory.Exists(_paths.Root))
        {
            Directory.Delete(_paths.Root, recursive: true);
        }
    }

    [Fact]
    public void Saves_Newest_First()
    {
        _store.Add(Entry("a"), 0);
        _store.Add(Entry("b"), 0);

        _store.Flush();

        Assert.Equal(["b", "a"], Reloaded().Select(e => e.Id));
    }

    [Fact]
    public void Keeps_Every_Field()
    {
        var entry = Entry("a");
        _store.Add(entry, 0);
        _store.Flush();

        Assert.Equal(entry, Reloaded().Single());
    }

    [Fact]
    public void Drops_Oldest_Past_Limit()
    {
        _store.Add(Entry("a"), 2);
        _store.Add(Entry("b"), 2);
        _store.Add(Entry("c"), 2);
        _store.Flush();

        Assert.Equal(["c", "b"], Reloaded().Select(e => e.Id));
    }

    [Fact]
    public void Zero_Keeps_All()
    {
        _store.Add(Entry("a"), 0);
        _store.Add(Entry("b"), 0);

        Assert.Equal(2, _store.List().Count);
    }

    [Fact]
    public void Deletes_Entry()
    {
        _store.Add(Entry("a"), 0);
        _store.Add(Entry("b"), 0);

        _store.Delete("a");
        _store.Flush();

        Assert.Equal(["b"], Reloaded().Select(e => e.Id));
    }

    [Fact]
    public void Clears_Folder()
    {
        _store.Add(Entry("a"), 0);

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
    public void Waits_Before_Writing()
    {
        _store.Add(Entry("a"), 0);

        Assert.False(File.Exists(_paths.HistoryFile));
    }

    [Fact]
    public void Writes_After_Delay()
    {
        using var store = new HistoryStore(_paths, _log, TimeSpan.FromMilliseconds(10));

        store.Add(Entry("a"), 0);

        Assert.True(SpinWait.SpinUntil(() => File.Exists(_paths.HistoryFile), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Writes_On_Dispose()
    {
        _store.Add(Entry("a"), 0);

        _store.Dispose();

        Assert.Equal(["a"], Reloaded().Select(e => e.Id));
    }

    [Fact]
    public void Clear_Drops_Pending_Write()
    {
        _store.Add(Entry("a"), 0);

        _store.Clear();
        _store.Flush();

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

    [Fact]
    public void Encrypts_File()
    {
        _store.Add(Entry("a"), 0);
        _store.Flush();

        Assert.DoesNotContain("Text a", File.ReadAllText(_paths.HistoryFile));
    }

    [Fact]
    public void Encrypts_Old_Plain_File()
    {
        Directory.CreateDirectory(_paths.HistoryFolder);
        File.WriteAllText(_paths.PlainHistoryFile, JsonSerializer.Serialize(new[] { Entry("a") }));

        Assert.Single(_store.List());
        _store.Flush();

        Assert.False(File.Exists(_paths.PlainHistoryFile));
        Assert.Equal(["a"], Reloaded().Select(e => e.Id));
    }

    [Fact]
    public void Locked_File_Keeps_History()
    {
        _store.Add(Entry("a"), 0);
        _store.Flush();
        using var store = new HistoryStore(_paths, _log);

        using (File.Open(_paths.HistoryFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => store.Add(Entry("b"), 0));
        }

        Assert.Single(Reloaded());
    }

    private IReadOnlyList<HistoryEntry> Reloaded()
    {
        using var store = new HistoryStore(_paths, _log);
        return store.List();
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
