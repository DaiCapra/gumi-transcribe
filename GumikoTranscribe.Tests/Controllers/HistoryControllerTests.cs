using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class HistoryControllerTests
{
    private readonly IHistoryStore _store = Substitute.For<IHistoryStore>();
    private readonly FakeSettings _settings = new();
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();
    private readonly IAppLog _log = Substitute.For<IAppLog>();
    private readonly HistoryController _controller;

    public HistoryControllerTests()
    {
        _controller = new HistoryController(_store, _settings.Store, _dictation, _log);
    }

    [Fact]
    public void Skips_Save_When_Off()
    {
        _dictation.Transcribed += Raise.Event<Action<Transcript>>(Transcript());

        _store.DidNotReceive().Add(Arg.Any<HistoryEntry>(), Arg.Any<int>());
    }

    [Fact]
    public void Saves_When_On()
    {
        _settings.Saved = _settings.Saved with { HistoryEnabled = true };
        var changed = 0;
        _controller.Changed += () => changed++;

        _dictation.Transcribed += Raise.Event<Action<Transcript>>(Transcript());

        _store.Received(1).Add(Arg.Is<HistoryEntry>(e => e.Text == "Hello" && e.ModelId == "tiny"), 10000);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Logs_Failed_Save_Without_Text()
    {
        _settings.Saved = _settings.Saved with { HistoryEnabled = true };
        _store.When(s => s.Add(Arg.Any<HistoryEntry>(), Arg.Any<int>())).Do(_ => throw new IOException("Disk full"));

        _dictation.Transcribed += Raise.Event<Action<Transcript>>(Transcript());

        _log.Received(1).Write(Arg.Is<string>(m => m.Contains("Disk full") && !m.Contains("Hello")));
    }

    [Fact]
    public async Task Turns_On()
    {
        await _controller.SetEnabledAsync(true);

        Assert.True(_settings.Saved.HistoryEnabled);
        Assert.True((await _controller.GetAsync()).Enabled);
    }

    [Fact]
    public async Task Saves_Limit()
    {
        await _controller.SetLimitAsync(50);

        Assert.Equal(50, (await _controller.GetAsync()).Limit);
    }

    [Fact]
    public async Task Clamps_Negative_Limit()
    {
        await _controller.SetLimitAsync(-5);

        Assert.Equal(0, _settings.Saved.HistoryLimit);
    }

    [Fact]
    public async Task Clears()
    {
        await _controller.ClearAsync();

        _store.Received(1).Clear();
    }

    private static Transcript Transcript() => new(
        "Hello", DateTimeOffset.Now, TimeSpan.FromSeconds(2), "tiny", "Tiny", TimeSpan.FromSeconds(0.3), UsedGpu: false);
}
