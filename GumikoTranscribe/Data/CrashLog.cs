using System.IO;

namespace GumikoTranscribe.Data;

/// <summary>
/// Writes each run's crashes to crash.log. The first crash of a run moves the older logs down a step
/// (crash.log to crash.prev-1.log, and so on), keeping <see cref="FilesKept"/> files in all.
/// </summary>
public sealed class CrashLog(AppPaths paths, TimeProvider? time = null) : ICrashLog
{
    public const int FilesKept = 5;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly object _lock = new();
    private bool _rotated;

    public void Write(string source, Exception exception)
    {
        try
        {
            var text = $"[{_time.GetLocalNow():yyyy-MM-dd HH:mm:ss.fff zzz}] {source}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";

            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(paths.CrashLogFile)!);

                if (!_rotated)
                {
                    _rotated = true;
                    try
                    {
                        Rotate();
                    }
                    catch
                    {
                        // A locked old log must not stop this crash being written.
                    }
                }

                File.AppendAllText(paths.CrashLogFile, text);
            }
        }
        catch
        {
            // This runs while the app is already failing; an error here must not hide the original one.
        }
    }

    /// <summary>The path of an older log: 0 is crash.log itself, 1 is crash.prev-1.log.</summary>
    public static string PreviousFile(AppPaths paths, int age)
    {
        if (age == 0)
        {
            return paths.CrashLogFile;
        }

        var name = $"{Path.GetFileNameWithoutExtension(paths.CrashLogFile)}.prev-{age}{Path.GetExtension(paths.CrashLogFile)}";
        return Path.Combine(Path.GetDirectoryName(paths.CrashLogFile)!, name);
    }

    private void Rotate()
    {
        File.Delete(PreviousFile(paths, FilesKept - 1));

        for (var age = FilesKept - 2; age >= 0; age--)
        {
            var from = PreviousFile(paths, age);
            if (File.Exists(from))
            {
                File.Move(from, PreviousFile(paths, age + 1));
            }
        }
    }
}
