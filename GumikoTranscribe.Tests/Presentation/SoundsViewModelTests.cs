using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation;
using GumikoTranscribe.Presentation.Settings;

namespace GumikoTranscribe.Tests.Presentation;

public class SoundsViewModelTests
{
    private readonly ISoundsController _controller = Substitute.For<ISoundsController>();
    private readonly IDialogs _dialogs = Substitute.For<IDialogs>();
    private readonly SoundsViewModel _viewModel;

    public SoundsViewModelTests()
    {
        _controller.GetAsync().Returns(new SoundsState(true, "C:\\sounds\\beep.wav", null));
        _viewModel = new SoundsViewModel(_controller, _dialogs);
    }

    [Fact]
    public async Task Shows_File_Name()
    {
        await _viewModel.LoadAsync();

        Assert.Equal("beep.wav", _viewModel.StartFileName);
        Assert.True(_viewModel.HasStartFile);
        Assert.False(_viewModel.HasStopFile);
    }

    [Fact]
    public async Task Saves_Chosen_File()
    {
        _dialogs.PickSoundFile().Returns("C:\\sounds\\ding.wav");
        _controller.SetFileAsync(SoundCue.Stop, "C:\\sounds\\ding.wav").Returns(true);

        await _viewModel.ChooseCommand.ExecuteAsync(SoundCue.Stop);

        await _controller.Received(1).SetFileAsync(SoundCue.Stop, "C:\\sounds\\ding.wav");
        Assert.Null(_viewModel.Error);
    }

    [Fact]
    public async Task Shows_Error_For_Bad_File()
    {
        _dialogs.PickSoundFile().Returns("C:\\notes.txt");
        _controller.SetFileAsync(SoundCue.Start, "C:\\notes.txt").Returns(false);

        await _viewModel.ChooseCommand.ExecuteAsync(SoundCue.Start);

        Assert.Equal(Strings.Sounds_Invalid, _viewModel.Error);
    }

    [Fact]
    public async Task Saves_Volume()
    {
        await _viewModel.LoadAsync();

        _viewModel.Volume = 80;

        await _controller.Received(1).SetVolumeAsync(80);
    }

    [Fact]
    public async Task Saves_Turning_Off()
    {
        await _viewModel.LoadAsync();

        _viewModel.Enabled = false;

        await _controller.Received(1).SetEnabledAsync(false);
    }
}
