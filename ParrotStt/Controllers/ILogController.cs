namespace ParrotStt.Controllers;

/// <param name="Number">Increases by one per line, so a reader can tell which lines it already has.</param>
/// <param name="Text">The line as shown, timestamp included.</param>
public sealed record LogLine(long Number, string Text);

public interface ILogController
{
    /// <summary>Raised for each new line. May be raised on any thread.</summary>
    event Action<LogLine>? Added;

    IReadOnlyList<LogLine> GetLines();

    void Clear();
}
