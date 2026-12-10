using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.HotKey;

namespace GumiTranscribe.Tests.Presentation;

public class HotKeyViewModelTests
{
    private static readonly Shortcut _default = new(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 0x20);

    private readonly IHotKeyController _controller = Substitute.For<IHotKeyController>();
    private readonly HotKeyViewModel _viewModel;

    public HotKeyViewModelTests()
    {
        _controller.Default.Returns(_default);
        _controller.GetCurrentAsync().Returns(new Shortcut(ShortcutModifiers.Win, 0x7B));
        _controller.TrySetAsync(Arg.Any<Shortcut>()).Returns(call => call.Arg<Shortcut>().IsValid);
        _viewModel = new HotKeyViewModel(_controller);
    }

    [Fact]
    public async Task Shows_Saved_Hot_Key()
    {
        await _viewModel.LoadAsync();

        Assert.Equal("Win+F12", _viewModel.BoxText);
    }

    [Fact]
    public async Task Shows_Error_On_Bad_Combo()
    {
        await _viewModel.CaptureAsync(ShortcutModifiers.Ctrl, 0);

        Assert.NotNull(_viewModel.Error);
    }

    [Fact]
    public async Task Saves_Captured_Combo()
    {
        await _viewModel.CaptureAsync(ShortcutModifiers.Ctrl, 0x7B);

        await _controller.Received(1).TrySetAsync(new Shortcut(ShortcutModifiers.Ctrl, 0x7B));
        Assert.Equal("Ctrl+F12", _viewModel.BoxText);
    }

    [Fact]
    public async Task Waits_For_Main_Key()
    {
        await _viewModel.CaptureAsync(ShortcutModifiers.Ctrl, null);

        Assert.Equal("Ctrl+…", _viewModel.BoxText);
        await _controller.DidNotReceive().TrySetAsync(Arg.Any<Shortcut>());
    }

    [Fact]
    public async Task Resets_To_Default()
    {
        await _viewModel.ResetCommand.ExecuteAsync(null);

        Assert.Equal("Ctrl+Alt+Space", _viewModel.BoxText);
    }

    [Fact]
    public async Task Saves_Consume_Choice()
    {
        await _viewModel.LoadAsync();

        _viewModel.Consume = true;

        await _controller.Received(1).SetConsumeAsync(true);
    }

    [Fact]
    public async Task Restores_Saved_On_Leave()
    {
        await _viewModel.LoadAsync();
        await _viewModel.CaptureAsync(ShortcutModifiers.Ctrl, null);

        _viewModel.EndCapture();

        Assert.Equal("Win+F12", _viewModel.BoxText);
    }

    [Fact]
    public void Pauses_While_Capturing()
    {
        _viewModel.BeginCapture();

        _controller.Received(1).Pause();
    }

    [Fact]
    public async Task Empties_Box_While_Capturing_And_Restores_It_After()
    {
        await _viewModel.LoadAsync();

        _viewModel.BeginCapture();
        Assert.Equal("", _viewModel.BoxText);

        _viewModel.EndCapture();
        Assert.Equal("Win+F12", _viewModel.BoxText);
    }
}
