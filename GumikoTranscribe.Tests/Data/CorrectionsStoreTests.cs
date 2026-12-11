using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class CorrectionsStoreTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
    private readonly CorrectionsStore _store;

    public CorrectionsStoreTests()
    {
        _store = new CorrectionsStore(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_paths.Root))
        {
            Directory.Delete(_paths.Root, recursive: true);
        }
    }

    [Fact]
    public void Starts_Empty()
    {
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Reads_Saved()
    {
        _store.Save([new Correction("their going", "they're going")]);

        Assert.Equal([new Correction("their going", "they're going")], new CorrectionsStore(_paths).List());
    }

    [Fact]
    public void Encrypts_File()
    {
        _store.Save([new Correction("their going", "they're going")]);

        Assert.DoesNotContain("going", File.ReadAllText(_paths.CorrectionsFile));
    }
}
