using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class SettingsControllerTests
{
    private readonly FakeSettings _settings = new(new AppSettings { ActiveModelId = "tiny" });
    private readonly IFolderOpener _folders = Substitute.For<IFolderOpener>();
    private readonly IStartupRegistration _startup = Substitute.For<IStartupRegistration>();
    private readonly IAudioDevices _microphones = Substitute.For<IAudioDevices>();
    private readonly SettingsController _controller;

    public SettingsControllerTests()
    {
        var catalog = TestModels.Catalog(
            TestModels.Create("tiny") with { Languages = ["en", "de"], DetectsLanguage = true },
            TestModels.Create("cohere") with { Languages = ["fr", "en"] });
        _microphones.List().Returns([new AudioDevice("usb", "USB Mic"), new AudioDevice("built-in", "Array Mic")]);
        _microphones.Default().Returns(new AudioDevice("built-in", "Array Mic"));
        _controller = new SettingsController(
            _settings.Store, catalog, new AppPaths("C:\\data"), _folders, _startup, _microphones, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Lists_Settings()
    {
        var state = await _controller.GetSettingsAsync();

        Assert.Null(state.Language);
        Assert.Equal("C:\\data", state.DataFolder);
    }

    [Fact]
    public async Task Lists_Active_Languages()
    {
        var state = await _controller.GetSettingsAsync();

        Assert.Equal([null, "en", "de"], state.Languages.Select(l => l.Code));
        Assert.Equal(["Detect automatically", "English", "Deutsch"], state.Languages.Select(l => l.Name));
    }

    [Fact]
    public async Task Hides_Detect_When_Unsupported()
    {
        _settings.Saved = _settings.Saved with { ActiveModelId = "cohere" };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal(["en", "fr"], state.Languages.Select(l => l.Code));
    }

    [Fact]
    public async Task Shows_Default_Language()
    {
        _settings.Saved = _settings.Saved with { ActiveModelId = "cohere", Language = null };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal("en", state.Language);
    }

    [Fact]
    public async Task Lists_All_Without_Model()
    {
        _settings.Saved = _settings.Saved with { ActiveModelId = null };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal(["en", "fr", "de"], state.Languages.Skip(1).Select(l => l.Code));
    }

    [Fact]
    public async Task Saves_Language()
    {
        await _controller.SetLanguageAsync("de");

        Assert.Equal("de", _settings.Saved.Language);
    }

    [Fact]
    public async Task Lists_App_Languages()
    {
        var state = await _controller.GetSettingsAsync();

        Assert.Equal([null, "en-US", "zh-Hans"], state.DisplayLanguages!.Take(3).Select(l => l.Code));
        Assert.Equal("English (United States)", state.DisplayLanguages![1].Name);
        Assert.Contains(state.DisplayLanguages!, l => l.Name == "Español");
    }

    [Fact]
    public async Task Saves_App_Language()
    {
        await _controller.SetDisplayLanguageAsync("en-US");

        Assert.Equal("en-US", _settings.Saved.DisplayLanguage);
    }

    [Fact]
    public async Task Raises_On_App_Language()
    {
        var raised = 0;
        _controller.DisplayLanguageChanged += (_, _) => raised++;

        await _controller.SetDisplayLanguageAsync("en-US");

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Raises_On_Model_Change()
    {
        var raised = 0;
        _controller.LanguagesChanged += (_, _) => raised++;

        _settings.Store.Changed += Raise.Event<Action<AppSettings>>(_settings.Saved with { ActiveModelId = "cohere" });
        _settings.Store.Changed += Raise.Event<Action<AppSettings>>(_settings.Saved with { ActiveModelId = "cohere", UseGpu = false });

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Lists_Microphones()
    {
        var state = await _controller.GetSettingsAsync();

        Assert.Equal([null, "built-in", "usb"], state.Microphones!.Select(m => m.Id));
        Assert.Equal("Windows default (Array Mic)", state.Microphones![0].Name);
    }

    [Fact]
    public async Task Keeps_Unplugged_Microphone()
    {
        _settings.Saved = _settings.Saved with { MicrophoneId = "gone" };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal("gone", state.Microphone);
        Assert.Equal(new MicrophoneOption("gone", "Not connected"), state.Microphones![^1]);
    }

    [Fact]
    public async Task Saves_Microphone()
    {
        await _controller.SetMicrophoneAsync("usb");

        Assert.Equal("usb", _settings.Saved.MicrophoneId);
    }

    [Fact]
    public async Task Saves_Use_Gpu()
    {
        await _controller.SetUseGpuAsync(false);

        Assert.False(_settings.Saved.UseGpu);
        Assert.False((await _controller.GetSettingsAsync()).UseGpu);
    }

    [Fact]
    public async Task Saves_Paste_Where_Started()
    {
        await _controller.SetPasteWhereStartedAsync(false);

        Assert.False(_settings.Saved.PasteWhereStarted);
        Assert.False((await _controller.GetSettingsAsync()).PasteWhereStarted);
    }

    [Fact]
    public async Task Saves_Skip_Silence()
    {
        await _controller.SetSkipSilenceAsync(false);

        Assert.False(_settings.Saved.SkipSilence);
        Assert.False((await _controller.GetSettingsAsync()).SkipSilence);
    }

    [Fact]
    public async Task Saves_Transcribe_While_Speaking()
    {
        await _controller.SetTranscribeWhileSpeakingAsync(false);

        Assert.False(_settings.Saved.TranscribeWhileSpeaking);
        Assert.False((await _controller.GetSettingsAsync()).TranscribeWhileSpeaking);
    }

    [Fact]
    public async Task Saves_Show_Text_While_Speaking()
    {
        await _controller.SetShowTextWhileSpeakingAsync(false);

        Assert.False(_settings.Saved.ShowTextWhileSpeaking);
        Assert.False((await _controller.GetSettingsAsync()).ShowTextWhileSpeaking);
    }

    [Fact]
    public async Task Saves_Paste_Text()
    {
        await _controller.SetPasteTextAsync(false);

        Assert.False(_settings.Saved.PasteText);
        Assert.False((await _controller.GetSettingsAsync()).PasteText);
    }

    [Fact]
    public async Task Saves_Start_With_Windows()
    {
        await _controller.SetStartWithWindowsAsync(true);

        _startup.Received(1).SetEnabled(true);
    }

    [Fact]
    public async Task Shows_Start_With_Windows()
    {
        _startup.IsEnabled.Returns(true);

        Assert.True((await _controller.GetSettingsAsync()).StartWithWindows);
    }

    [Fact]
    public async Task Saves_Minimize_To_Taskbar()
    {
        await _controller.SetMinimizeToTrayAsync(false);
        _settings.RaiseChanged();

        Assert.False(_settings.Saved.MinimizeToTray);
        Assert.False(_controller.MinimizeToTray);
    }

    [Fact]
    public async Task Saves_Close_To_Quit()
    {
        await _controller.SetCloseToTrayAsync(false);
        _settings.RaiseChanged();

        Assert.False(_settings.Saved.CloseToTray);
        Assert.False(_controller.CloseToTray);
    }

    [Fact]
    public async Task Remembers_Close_Hint()
    {
        await _controller.SetCloseToTrayHintShownAsync();

        Assert.True(_settings.Saved.CloseToTrayHintShown);
        Assert.True(_controller.CloseToTrayHintShown);
    }

    [Fact]
    public async Task Saves_Start_Normal()
    {
        await _controller.SetStartMinimizedAsync(false);
        _settings.RaiseChanged();

        Assert.False(_settings.Saved.StartMinimized);
        Assert.False(_controller.StartMinimized);
    }

    [Fact]
    public async Task Turns_Off_Animations()
    {
        await _controller.SetAnimationsAsync(false);
        _settings.RaiseChanged();

        Assert.False(_settings.Saved.Animations);
        Assert.False(_controller.Animations);
    }

    [Fact]
    public async Task Opens_Data_Folder()
    {
        await _controller.OpenDataFolderAsync();

        _folders.Received(1).Open("C:\\data");
    }

    [Fact]
    public void Names_Unknown_Code()
    {
        Assert.Equal("Javanese", LanguageName.Of("jw"));
        Assert.Equal("xx", LanguageName.Of("xx"));
    }

    [Fact]
    public void Names_In_Own_Language()
    {
        Assert.Equal("Deutsch", LanguageName.NativeOf("de"));
        Assert.Equal("Français", LanguageName.NativeOf("fr"));
        Assert.Equal("Basa Jawa", LanguageName.NativeOf("jw"));
    }

    [Fact]
    public void Orders_By_English_Name()
    {
        Assert.Equal(["ja", "sv"], LanguageOrder.ByEnglishName(["sv", "ja"]));
    }

    [Fact]
    public async Task Resets_Settings()
    {
        _settings.Saved = _settings.Saved with { UseGpu = false, HotKey = new HotKey(HotKeyModifiers.Alt, 0x41) };

        await _controller.ResetAsync();

        Assert.True(_settings.Saved.UseGpu);
        Assert.Equal(HotKey.Default, _settings.Saved.HotKey);
        _startup.Received(1).SetEnabled(true);
    }

    [Fact]
    public async Task Reset_Keeps_Model()
    {
        _settings.Saved = _settings.Saved with { HistoryEnabled = true };

        await _controller.ResetAsync();

        Assert.Equal("tiny", _settings.Saved.ActiveModelId);
        Assert.True(_settings.Saved.HistoryEnabled);
    }

    [Fact]
    public async Task Reset_Keeps_Words()
    {
        _settings.Saved = _settings.Saved with { Vocabulary = ["GitHub"] };

        await _controller.ResetAsync();

        Assert.Equal(["GitHub"], _settings.Saved.Vocabulary);
    }
}
