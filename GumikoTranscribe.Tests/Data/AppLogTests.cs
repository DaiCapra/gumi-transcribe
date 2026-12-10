using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class AppLogTests
{
    private readonly AppLog _log = new();

    [Fact]
    public void Writes_Entry()
    {
        _log.Write("hello");

        Assert.Equal("hello", Assert.Single(_log.GetEntries()).Message);
    }

    [Fact]
    public void Numbers_Entries()
    {
        _log.Write("one");
        _log.Write("two");

        Assert.Equal([1, 2], _log.GetEntries().Select(e => e.Number));
    }

    [Fact]
    public void Raises_Added()
    {
        LogEntry? added = null;
        _log.Added += entry => added = entry;

        _log.Write("hello");

        Assert.Equal("hello", added?.Message);
    }

    [Fact]
    public void Drops_Oldest()
    {
        for (var i = 0; i <= AppLog.Capacity; i++)
        {
            _log.Write("line");
        }

        Assert.Equal(AppLog.Capacity, _log.GetEntries().Count);
        Assert.Equal(2, _log.GetEntries()[0].Number);
    }

    [Fact]
    public void Clears_Entries()
    {
        _log.Write("hello");

        _log.Clear();

        Assert.Empty(_log.GetEntries());
    }
}
