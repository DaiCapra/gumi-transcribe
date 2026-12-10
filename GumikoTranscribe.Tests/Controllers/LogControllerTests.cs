using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class LogControllerTests
{
    private static readonly LogEntry _entry = new(1, new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero), "hello");

    private readonly IAppLog _log = Substitute.For<IAppLog>();
    private readonly LogController _controller;

    public LogControllerTests()
    {
        _controller = new LogController(_log);
    }

    [Fact]
    public async Task Formats_Line()
    {
        _log.GetEntries().Returns([_entry]);

        Assert.Equal("03:04:05.678  hello", Assert.Single(await _controller.GetLinesAsync()).Text);
    }

    [Fact]
    public void Forwards_New_Lines()
    {
        LogLine? added = null;
        _controller.Added += line => added = line;

        _log.Added += Raise.Event<Action<LogEntry>>(_entry);

        Assert.Equal(1, added?.Number);
    }

    [Fact]
    public void Clears_Log()
    {
        _controller.Clear();

        _log.Received(1).Clear();
    }
}
