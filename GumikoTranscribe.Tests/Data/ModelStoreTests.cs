using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class ModelStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly ModelInfo _model = new("tiny", "Tiny", "", "ggml-tiny.bin", new Uri("https://example.test/ggml-tiny.bin"), 10, "");
    private readonly ModelStore _store;

    public ModelStoreTests()
    {
        _store = new ModelStore(new AppPaths(_root));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Finds_Downloaded_Model()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_store.GetPath(_model))!);
        File.WriteAllText(_store.GetPath(_model), "model");

        Assert.True(_store.IsDownloaded(_model));
    }

    [Fact]
    public void Missing_Model_Not_Downloaded()
    {
        Assert.False(_store.IsDownloaded(_model));
        Assert.Equal(0, _store.GetPartialSize(_model));
    }

    [Fact]
    public void Measures_Partial_File()
    {
        File.WriteAllText(_store.GetPartialPath(_model), "abc");

        Assert.Equal(3, _store.GetPartialSize(_model));
    }

    [Fact]
    public void Promotes_Partial_File()
    {
        File.WriteAllText(_store.GetPartialPath(_model), "model");

        _store.Promote(_model);

        Assert.True(_store.IsDownloaded(_model));
        Assert.False(File.Exists(_store.GetPartialPath(_model)));
    }

    [Fact]
    public void Deletes_Model()
    {
        File.WriteAllText(_store.GetPartialPath(_model), "partial");
        File.WriteAllText(_store.GetPath(_model), "model");

        _store.Delete(_model);

        Assert.False(_store.IsDownloaded(_model));
        Assert.Equal(0, _store.GetPartialSize(_model));
    }

    [Fact]
    public void Ignores_Missing_Files()
    {
        _store.Delete(_model);
        _store.DeletePartial(_model);
    }
}
