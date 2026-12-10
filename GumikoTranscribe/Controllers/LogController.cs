using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class LogController : ILogController
{
    private readonly IAppLog _log;

    public LogController(IAppLog log)
    {
        _log = log;
        _log.Added += entry => Added?.Invoke(ToLine(entry));
    }

    public event Action<LogLine>? Added;

    public Task<IReadOnlyList<LogLine>> GetLinesAsync() =>
        Task.Run<IReadOnlyList<LogLine>>(() => _log.GetEntries().Select(ToLine).ToList());

    public void Clear() => _log.Clear();

    private static LogLine ToLine(LogEntry entry) =>
        new(entry.Number, $"{entry.Time:HH:mm:ss.fff}  {entry.Message}");
}
