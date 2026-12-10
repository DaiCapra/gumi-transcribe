using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Controllers;

public class HotKeyControllerTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IKeyboardHook _hook = Substitute.For<IKeyboardHook>();
    private readonly HotKeyController _controller;
    private AppSettings _saved = new();

    public HotKeyControllerTests()
    {
        _settings.Load().Returns(_ => _saved);
        _settings.Update(Arg.Any<Func<AppSettings, AppSettings>>())
            .Returns(call => _saved = call.Arg<Func<AppSettings, AppSettings>>()(_saved));
        _controller = new HotKeyController(_settings, _hook, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Defaults_Hot_Key()
    {
        Assert.Equal("Ctrl+Alt+Space", (await _controller.GetCurrentAsync()).Display);
    }

    [Fact]
    public async Task Saves_Hot_Key()
    {
        Assert.True(await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.Win, 0x7B)));

        Assert.Equal(new HotKey(HotKeyModifiers.Win, 0x7B), _saved.HotKey);
        _hook.Received(1).SetCombo(new HotKey(HotKeyModifiers.Win, 0x7B));
    }

    [Fact]
    public async Task Rejects_Bad_Hot_Key()
    {
        Assert.False(await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.Ctrl, 0x11)));

        _settings.DidNotReceive().Update(Arg.Any<Func<AppSettings, AppSettings>>());
        _hook.DidNotReceive().SetCombo(Arg.Any<HotKey>());
    }

    [Fact]
    public async Task Saves_Consume()
    {
        await _controller.SetConsumeAsync(false);

        Assert.False(_saved.HotKey.Consume);
        _hook.Received(1).SetCombo(HotKey.Default with { Consume = false });
    }

    [Fact]
    public async Task Keeps_Consume_On_Change()
    {
        await _controller.SetConsumeAsync(false);

        await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.None, 0xE2));

        Assert.Equal(new HotKey(HotKeyModifiers.None, 0xE2, Consume: false), _saved.HotKey);
    }
}
