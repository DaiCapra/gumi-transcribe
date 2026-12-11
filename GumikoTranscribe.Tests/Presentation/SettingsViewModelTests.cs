using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation;
using GumikoTranscribe.Presentation.Settings;

namespace GumikoTranscribe.Tests.Presentation;

public class SettingsViewModelTests
{
    private static readonly LanguageOption[] _languages =
        [new(null, "Auto"), new("en", "English"), new("de", "German")];

    private static readonly MicrophoneOption[] _microphones =
        [new(null, "Windows default"), new("usb", "USB Mic")];

    private static readonly LanguageOption[] _displayLanguages =
        [new(null, "Windows default"), new("en-US", "English (United States)")];

    private readonly ISettingsController _controller = Substitute.For<ISettingsController>();
    private readonly IDialogs _dialogs = Substitute.For<IDialogs>();
    private readonly SettingsViewModel _viewModel;

    public SettingsViewModelTests()
    {
        _controller.GetSettingsAsync().Returns(
            new SettingsState("de", _languages, "C:\\data", UseGpu: true, Microphone: "usb", Microphones: _microphones,
                DisplayLanguage: "en-US", DisplayLanguages: _displayLanguages));
        _viewModel = new SettingsViewModel(_controller, _dialogs);
        _viewModel.LoadAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void Shows_Settings()
    {
        Assert.Equal("de", _viewModel.LanguagePicker.SelectedKey);
        Assert.Equal("German", _viewModel.LanguagePicker.Text);
        Assert.Equal(3, _viewModel.LanguagePicker.Options.Count);
        Assert.Equal("C:\\data", _viewModel.DataFolder);
        _controller.DidNotReceive().SetLanguageAsync(Arg.Any<string?>());
    }

    [Fact]
    public void Saves_Language()
    {
        _viewModel.LanguagePicker.PickCommand.Execute(_viewModel.LanguagePicker.Options[0]);

        _controller.Received(1).SetLanguageAsync(null);
    }

    [Fact]
    public void Locks_Single_Language()
    {
        _controller.GetSettingsAsync().Returns(new SettingsState("en", [new("en", "English")], "C:\\data", UseGpu: true));

        _controller.LanguagesChanged += Raise.Event<EventHandler>(_controller, EventArgs.Empty);

        Assert.False(_viewModel.CanChooseLanguage);
        Assert.Contains("English", _viewModel.LanguageToolTip);
    }

    [Fact]
    public void Allows_Several_Languages()
    {
        Assert.True(_viewModel.CanChooseLanguage);
    }

    [Fact]
    public void Shows_Unlisted_As_Auto()
    {
        _controller.GetSettingsAsync().Returns(new SettingsState("fr", _languages, "C:\\data", UseGpu: true));

        _controller.LanguagesChanged += Raise.Event<EventHandler>(_controller, EventArgs.Empty);

        Assert.Null(_viewModel.LanguagePicker.SelectedKey);
        _controller.DidNotReceive().SetLanguageAsync(Arg.Any<string?>());
    }

    [Fact]
    public void Shows_Microphone()
    {
        Assert.Equal("USB Mic", _viewModel.Microphone?.Name);
        _controller.DidNotReceive().SetMicrophoneAsync(Arg.Any<string?>());
    }

    [Fact]
    public void Saves_Microphone()
    {
        _viewModel.Microphone = _viewModel.Microphones[0];

        _controller.Received(1).SetMicrophoneAsync(null);
    }

    [Fact]
    public void Saves_Keep_Open()
    {
        _viewModel.KeepMicrophoneOpenSeconds = 60;

        _controller.Received(1).SetKeepMicrophoneOpenAsync(60);
    }

    [Fact]
    public async Task Refreshes_Microphones()
    {
        _controller.GetMicrophonesAsync().Returns([.. _microphones, new MicrophoneOption("new", "New Mic")]);

        await _viewModel.RefreshMicrophonesCommand.ExecuteAsync(null);

        Assert.Equal(3, _viewModel.Microphones.Count);
        Assert.Equal("usb", _viewModel.Microphone?.Id);
        await _controller.DidNotReceive().SetMicrophoneAsync(Arg.Any<string?>());
    }

    [Fact]
    public void Shows_App_Language()
    {
        Assert.Equal("English (United States)", _viewModel.DisplayLanguage?.Name);
        _controller.DidNotReceive().SetDisplayLanguageAsync(Arg.Any<string?>());
    }

    [Fact]
    public void Saves_App_Language()
    {
        _viewModel.DisplayLanguage = _viewModel.DisplayLanguages[0];

        _controller.Received(1).SetDisplayLanguageAsync(null);
    }

    [Fact]
    public void Shows_Gpu_Choice()
    {
        Assert.True(_viewModel.UseGpu);
        _controller.DidNotReceive().SetUseGpuAsync(Arg.Any<bool>());
    }

    [Fact]
    public void Saves_Gpu_Choice()
    {
        _viewModel.UseGpu = false;

        _controller.Received(1).SetUseGpuAsync(false);
    }

    [Fact]
    public void Saves_Paste_Choice()
    {
        _viewModel.PasteText = false;

        _controller.Received(1).SetPasteTextAsync(false);
    }

    [Fact]
    public void Saves_Paste_Where_Started()
    {
        _viewModel.PasteWhereStarted = false;

        _controller.Received(1).SetPasteWhereStartedAsync(false);
    }

    [Fact]
    public void Saves_Skip_Silence()
    {
        _viewModel.SkipSilence = false;

        _controller.Received(1).SetSkipSilenceAsync(false);
    }

    [Fact]
    public void Saves_Transcribe_While_Speaking()
    {
        _viewModel.TranscribeWhileSpeaking = false;

        _controller.Received(1).SetTranscribeWhileSpeakingAsync(false);
    }

    [Fact]
    public void Saves_Show_Text_While_Speaking()
    {
        _viewModel.ShowTextWhileSpeaking = false;

        _controller.Received(1).SetShowTextWhileSpeakingAsync(false);
    }

    [Fact]
    public void Saves_Start_With_Windows()
    {
        _viewModel.StartWithWindows = true;

        _controller.Received(1).SetStartWithWindowsAsync(true);
    }

    [Fact]
    public void Saves_Startup_Choice()
    {
        _viewModel.StartMinimized = true;

        _controller.Received(1).SetStartMinimizedAsync(true);
    }

    [Fact]
    public void Saves_Minimize_Choice()
    {
        _viewModel.MinimizeToTray = false;

        _controller.Received(1).SetMinimizeToTrayAsync(false);
    }

    [Fact]
    public void Saves_Close_Choice()
    {
        _viewModel.CloseToTray = false;

        _controller.Received(1).SetCloseToTrayAsync(false);
    }

    [Fact]
    public void Saves_Animations()
    {
        _viewModel.Animations = false;

        _controller.Received(1).SetAnimationsAsync(false);
    }

    [Fact]
    public void Opens_Data_Folder()
    {
        _viewModel.OpenDataFolderCommand.Execute(null);

        _controller.Received(1).OpenDataFolderAsync();
    }

    [Fact]
    public async Task Resets_When_Confirmed()
    {
        _dialogs.Confirm(Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        await _viewModel.ResetCommand.ExecuteAsync(null);

        await _controller.Received(1).ResetAsync();
    }

    [Fact]
    public async Task Keeps_Settings_When_Cancelled()
    {
        await _viewModel.ResetCommand.ExecuteAsync(null);

        await _controller.DidNotReceive().ResetAsync();
    }
}
