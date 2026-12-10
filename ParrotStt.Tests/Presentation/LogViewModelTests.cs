using NSubstitute;
using ParrotStt.Controllers;
using ParrotStt.Presentation.Log;

namespace ParrotStt.Tests.Presentation;

public class LogViewModelTests
{
    private readonly ILogController _controller = Substitute.For<ILogController>();

    [Fact]
    public void Lists_Lines()
    {
        _controller.GetLines().Returns([new LogLine(1, "one"), new LogLine(2, "two")]);

        Assert.Equal(["one", "two"], Create().Lines);
    }

    [Fact]
    public void Adds_New_Line()
    {
        var viewModel = Create();

        Add(1, "one");

        Assert.Equal(["one"], viewModel.Lines);
    }

    [Fact]
    public void Skips_Repeated_Line()
    {
        _controller.GetLines().Returns([new LogLine(1, "one")]);
        var viewModel = Create();

        Add(1, "one");

        Assert.Single(viewModel.Lines);
    }

    [Fact]
    public void Caps_Lines()
    {
        var lines = Enumerable.Range(1, LogViewModel.Capacity + 10).Select(i => new LogLine(i, $"line {i}")).ToList();
        _controller.GetLines().Returns(lines);

        var viewModel = Create();

        Assert.Equal(LogViewModel.Capacity, viewModel.Lines.Count);
        Assert.Equal("line 11", viewModel.Lines[0]);
    }

    [Fact]
    public void Joins_All_Text()
    {
        _controller.GetLines().Returns([new LogLine(1, "one"), new LogLine(2, "two")]);

        Assert.Equal("one" + Environment.NewLine + "two", Create().GetAllText());
    }

    [Fact]
    public void Clears_Lines()
    {
        _controller.GetLines().Returns([new LogLine(1, "one")]);
        var viewModel = Create();

        viewModel.ClearCommand.Execute(null);

        Assert.Empty(viewModel.Lines);
        _controller.Received(1).Clear();
    }

    private LogViewModel Create() => new(_controller);

    private void Add(long number, string text) =>
        _controller.Added += Raise.Event<Action<LogLine>>(new LogLine(number, text));
}
