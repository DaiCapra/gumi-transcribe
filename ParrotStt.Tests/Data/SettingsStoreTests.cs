using ParrotStt.Data;

namespace ParrotStt.Tests.Data;

public class SettingsStoreTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
    private readonly SettingsStore _store;

    public SettingsStoreTests()
    {
        _store = new SettingsStore(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_paths.Root))
        {
            Directory.Delete(_paths.Root, recursive: true);
        }
    }

    [Fact]
    public void Saves_Active_Model()
    {
        _store.Save(new AppSettings { ActiveModelId = "tiny" });

        Assert.Equal("tiny", new SettingsStore(_paths).Load().ActiveModelId);
    }

    [Fact]
    public void Saves_Repository()
    {
        _store.Save(new AppSettings { ModelRepository = "me/mirror" });

        Assert.Equal("me/mirror", new SettingsStore(_paths).Load().ModelRepository);
    }

    [Fact]
    public void Updates_One_Setting()
    {
        _store.Save(new AppSettings { ActiveModelId = "tiny" });

        _store.Update(current => current with { ModelRepository = "me/mirror" });

        var saved = new SettingsStore(_paths).Load();
        Assert.Equal("tiny", saved.ActiveModelId);
        Assert.Equal("me/mirror", saved.ModelRepository);
    }

    [Fact]
    public void Defaults_Repository()
    {
        Assert.Equal(ModelRepository.Default, _store.Load().ModelRepository);
    }

    [Fact]
    public void Saves_Hot_Key_And_Microphone()
    {
        var hotKey = new HotKey(HotKeyModifiers.Ctrl | HotKeyModifiers.Shift, 0x7B);

        _store.Save(new AppSettings { HotKey = hotKey, MicrophoneId = "mic-1" });

        var saved = new SettingsStore(_paths).Load();
        Assert.Equal(hotKey, saved.HotKey);
        Assert.Equal("mic-1", saved.MicrophoneId);
    }

    [Fact]
    public void Defaults_Hot_Key()
    {
        Assert.Equal(HotKey.Default, _store.Load().HotKey);
    }

    [Fact]
    public void Consumes_When_Not_Saved()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, """{ "HotKey": { "Modifiers": 3, "VirtualKey": 32 } }""");

        Assert.True(_store.Load().HotKey.Consume);
    }

    [Fact]
    public void Defaults_When_Missing()
    {
        Assert.Null(_store.Load().ActiveModelId);
    }

    [Fact]
    public void Defaults_When_Corrupt()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, "{ not json");

        Assert.Null(_store.Load().ActiveModelId);
    }
}
