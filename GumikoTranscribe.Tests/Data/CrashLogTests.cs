using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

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
    public void Keeps_Previous_Run()
    {
        _log.Write("Old", new Exception("one"));
        new CrashLog(_paths).Write("New", new Exception("two"));

        Assert.Contains("one", File.ReadAllText(CrashLog.PreviousFile(_paths, 1)));
        Assert.DoesNotContain("one", File.ReadAllText(_paths.CrashLogFile));
    }

    [Fact]
    public void Keeps_Five_Files()
    {
        for (var run = 0; run < 7; run++)
        {
            new CrashLog(_paths).Write("Run", new Exception($"run {run}"));
        }

        var files = Directory.GetFiles(Path.GetDirectoryName(_paths.CrashLogFile)!);
        Assert.Equal(CrashLog.FilesKept, files.Length);
        Assert.Contains("run 2", File.ReadAllText(CrashLog.PreviousFile(_paths, 4)));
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
