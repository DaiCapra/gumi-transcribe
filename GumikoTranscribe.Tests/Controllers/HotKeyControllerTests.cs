using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class HotKeyControllerTests
{
    private readonly FakeSettings _settings = new();
    private readonly IKeyboardHook _hook = Substitute.For<IKeyboardHook>();
    private readonly HotKeyController _controller;

    public HotKeyControllerTests()
    {
        _controller = new HotKeyController(_settings.Store, _hook, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Defaults_Hot_Key()
    {
        Assert.Equal("Ctrl+Space", (await _controller.GetCurrentAsync()).Display);
    }

    [Fact]
    public async Task Saves_Hot_Key()
    {
        Assert.True(await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.Win, 0x7B)));

        Assert.Equal(new HotKey(HotKeyModifiers.Win, 0x7B), _settings.Saved.HotKey);
        _hook.Received(1).SetCombo(new HotKey(HotKeyModifiers.Win, 0x7B));
    }

    [Fact]
    public async Task Rejects_Bad_Hot_Key()
    {
        Assert.False(await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.Ctrl, 0x11)));

        _settings.Store.DidNotReceive().Update(Arg.Any<Func<AppSettings, AppSettings>>());
        _hook.DidNotReceive().SetCombo(Arg.Any<HotKey>());
    }

    [Fact]
    public async Task Saves_Consume()
    {
        await _controller.SetConsumeAsync(false);

        Assert.False(_settings.Saved.HotKey.Consume);
        _hook.Received(1).SetCombo(HotKey.Default with { Consume = false });
    }

    [Fact]
    public async Task Keeps_Consume_On_Change()
    {
        await _controller.SetConsumeAsync(false);

        await _controller.TrySetAsync(new Shortcut(ShortcutModifiers.None, 0xE2));

        Assert.Equal(new HotKey(HotKeyModifiers.None, 0xE2, Consume: false), _settings.Saved.HotKey);
    }

    [Fact]
    public void Follows_Saved_Hot_Key()
    {
        var hotKey = new HotKey(HotKeyModifiers.Alt, 0x41);
        _settings.Saved = _settings.Saved with { HotKey = hotKey };

        _settings.RaiseChanged();

        _hook.Received(1).SetCombo(hotKey);
    }
}
