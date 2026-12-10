namespace GumikoTranscribe.Data;

/// <summary>Records unexpected errors in a file, so they survive the app closing.</summary>
public interface ICrashLog
{
    /// <summary>Appends the error to the crash log file. Never throws.</summary>
    /// <param name="source">Where the error was caught, for example "Startup".</param>
    void Write(string source, Exception exception);
}
