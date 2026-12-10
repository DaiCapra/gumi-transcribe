using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class JsonFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    private string File1 => Path.Combine(_folder, "sub", "file.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Round_Trips()
    {
        JsonFile.Write(File1, new List<string> { "a", "b" });

        Assert.Equal(["a", "b"], JsonFile.Read<List<string>>(File1));
    }

    [Fact]
    public void Missing_Reads_Null()
    {
        Assert.Null(JsonFile.Read<List<string>>(File1));
    }

    [Fact]
    public void Leaves_No_Temp_File()
    {
        JsonFile.Write(File1, new List<string>());

        Assert.False(File.Exists(File1 + ".tmp"));
    }

    [Fact]
    public void Waits_For_Locked_File()
    {
        JsonFile.Write(File1, new List<string> { "a" });
        var file = File.Open(File1, FileMode.Open, FileAccess.Read, FileShare.None);
        // Its own thread, not the thread pool, which a busy test run can hold up past every retry.
        new Thread(() =>
        {
            Thread.Sleep(100);
            file.Dispose();
        }).Start();

        JsonFile.Write(File1, new List<string> { "b" });

        Assert.Equal(["b"], JsonFile.Read<List<string>>(File1));
    }

    [Fact]
    public void Sets_Aside_Bad_File()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File1)!);
        File.WriteAllText(File1, "{ not json");

        Assert.Empty(JsonFile.ReadOrSetAside<List<string>>(File1, () => []));
        Assert.True(File.Exists(File1 + ".unreadable"));
    }
}
