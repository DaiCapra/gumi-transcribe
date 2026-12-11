using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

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
    public void Saves_Language()
    {
        _store.Save(new AppSettings { Language = "de" });

        Assert.Equal("de", new SettingsStore(_paths).Load().Language);
    }

    [Fact]
    public void Updates_One_Setting()
    {
        _store.Save(new AppSettings { ActiveModelId = "tiny" });

        _store.Update(current => current with { Language = "de" });

        var saved = new SettingsStore(_paths).Load();
        Assert.Equal("tiny", saved.ActiveModelId);
        Assert.Equal("de", saved.Language);
    }

    [Fact]
    public void Keeps_Unknown_Settings()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, """{ "FutureSetting": [1, 2] }""");

        _store.Update(current => current with { Language = "de" });

        Assert.Contains("\"FutureSetting\"", File.ReadAllText(_paths.SettingsFile));
    }

    [Fact]
    public void Defaults_Language()
    {
        Assert.Null(_store.Load().Language);
    }

    [Fact]
    public void Ignores_Old_Repository()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, """{ "ActiveModelId": "tiny", "ModelRepository": "me/mirror" }""");

        Assert.Equal("tiny", _store.Load().ActiveModelId);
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
    public void History_Off_By_Default()
    {
        Assert.False(_store.Load().HistoryEnabled);
    }

    [Fact]
    public void Defaults_To_Gpu()
    {
        Assert.True(_store.Load().UseGpu);
    }

    [Fact]
    public void Defaults_To_Tray()
    {
        Assert.True(_store.Load().MinimizeToTray);
    }

    [Fact]
    public void Closes_To_Tray_By_Default()
    {
        Assert.True(_store.Load().CloseToTray);
    }

    [Fact]
    public void Starts_Open_By_Default()
    {
        Assert.False(_store.Load().StartMinimized);
    }

    [Fact]
    public void Animates_By_Default()
    {
        Assert.True(_store.Load().Animations);
    }

    [Fact]
    public void Raises_Changed()
    {
        AppSettings? changed = null;
        _store.Changed += settings => changed = settings;

        _store.Update(current => current with { UseGpu = false });

        Assert.False(changed?.UseGpu);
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

    [Fact]
    public void Keeps_Corrupt_File_Aside()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, "{ not json");

        _store.Load();

        Assert.Equal("{ not json", File.ReadAllText(_paths.SettingsFile + ".unreadable"));
    }

    [Fact]
    public void Locked_File_Not_Overwritten()
    {
        _store.Save(new AppSettings { ActiveModelId = "tiny" });
        var store = new SettingsStore(_paths);

        using (File.Open(_paths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => store.Update(current => current with { Language = "de" }));
        }

        Assert.Equal("tiny", store.Load().ActiveModelId);
    }
}
