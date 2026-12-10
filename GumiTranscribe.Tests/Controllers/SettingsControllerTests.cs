using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Controllers;

public class SettingsControllerTests
{
    private readonly FakeSettings _settings = new(new AppSettings { ActiveModelId = "tiny" });
    private readonly IFolderOpener _folders = Substitute.For<IFolderOpener>();
    private readonly IStartupRegistration _startup = Substitute.For<IStartupRegistration>();
    private readonly SettingsController _controller;

    public SettingsControllerTests()
    {
        var catalog = TestModels.Catalog(
            TestModels.Create("tiny") with { Languages = ["en", "de"], DetectsLanguage = true },
            TestModels.Create("cohere") with { Languages = ["fr", "en"] });
        _controller = new SettingsController(
            _settings.Store, catalog, new AppPaths("C:\\data"), _folders, _startup, Substitute.For<IAppLog>());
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
        Assert.Equal(["Auto", "English", "German"], state.Languages.Select(l => l.Name));
    }

    [Fact]
    public async Task Names_Default_Language()
    {
        _settings.Saved = _settings.Saved with { ActiveModelId = "cohere" };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal("Auto (English)", state.Languages[0].Name);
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
    public void Raises_On_Model_Change()
    {
        var raised = 0;
        _controller.LanguagesChanged += (_, _) => raised++;

        _settings.Store.Changed += Raise.Event<Action<AppSettings>>(_settings.Saved with { ActiveModelId = "cohere" });
        _settings.Store.Changed += Raise.Event<Action<AppSettings>>(_settings.Saved with { ActiveModelId = "cohere", UseGpu = false });

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Saves_Use_Gpu()
    {
        await _controller.SetUseGpuAsync(false);

        Assert.False(_settings.Saved.UseGpu);
        Assert.False((await _controller.GetSettingsAsync()).UseGpu);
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
    public async Task Saves_Start_Normal()
    {
        await _controller.SetStartMinimizedAsync(false);
        _settings.RaiseChanged();

        Assert.False(_settings.Saved.StartMinimized);
        Assert.False(_controller.StartMinimized);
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
}
