using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Data;

public class CrashLogTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
    private readonly CrashLog _log;

    public CrashLogTests()
    {
        _log = new CrashLog(_paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(_paths.Root))
        {
            Directory.Delete(_paths.Root, recursive: true);
        }
    }

    [Fact]
    public void Writes_Crash()
    {
        _log.Write("Startup", new InvalidOperationException("boom"));

        var text = File.ReadAllText(_paths.CrashLogFile);
        Assert.Contains("Startup", text);
        Assert.Contains("boom", text);
    }

    [Fact]
    public void Appends_Crashes()
    {
        _log.Write("First", new Exception("one"));
        _log.Write("Second", new Exception("two"));

        var text = File.ReadAllText(_paths.CrashLogFile);
        Assert.Contains("one", text);
        Assert.Contains("two", text);
    }

    [Fact]
    public void Never_Throws()
    {
        // A file where the logs folder should be makes the write impossible.
        Directory.CreateDirectory(_paths.Root);
        File.WriteAllText(Path.Combine(_paths.Root, "logs"), "");

        _log.Write("Startup", new Exception("boom"));
    }
}
