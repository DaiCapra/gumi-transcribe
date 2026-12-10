using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class AppPathsTests : IDisposable
{
    private readonly string _temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly string _old;
    private readonly AppPaths _paths;

    public AppPathsTests()
    {
        _old = Path.Combine(_temp, "old");
        _paths = new AppPaths(Path.Combine(_temp, "new"));
        Directory.CreateDirectory(_old);
        File.WriteAllText(Path.Combine(_old, "settings.json"), "old");
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Moves_Old_Files()
    {
        _paths.MoveFrom(_old);

        Assert.Equal("old", File.ReadAllText(_paths.SettingsFile));
        Assert.False(Directory.Exists(_old));
    }

    [Fact]
    public void Deletes_Everything()
    {
        Directory.CreateDirectory(_paths.ModelsFolder);
        File.WriteAllText(Path.Combine(_paths.ModelsFolder, "base.bin"), "model");
        File.WriteAllText(_paths.SettingsFile, "settings");

        _paths.Delete();

        Assert.False(Directory.Exists(_paths.Root));
    }

    [Fact]
    public void Deletes_What_It_Can()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, "settings");
        var open = Path.Combine(_paths.Root, "open.txt");
        File.WriteAllText(open, "");

        using (File.Open(open, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _paths.Delete();
        }

        Assert.False(File.Exists(_paths.SettingsFile));
    }

    [Fact]
    public void Keeps_Existing_Files()
    {
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(_paths.SettingsFile, "new");

        _paths.MoveFrom(_old);

        Assert.Equal("new", File.ReadAllText(_paths.SettingsFile));
    }
}
