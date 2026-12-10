using System.IO;

namespace GumiTranscribe.Data;

public sealed class CrashLog(AppPaths paths, TimeProvider? time = null) : ICrashLog
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly object _lock = new();

    public void Write(string source, Exception exception)
    {
        try
        {
            var text = $"[{_time.GetLocalNow():yyyy-MM-dd HH:mm:ss.fff zzz}] {source}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";

            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(paths.CrashLogFile)!);
                File.AppendAllText(paths.CrashLogFile, text);
            }
        }
        catch
        {
            // This runs while the app is already failing; an error here must not hide the original one.
        }
    }
}
