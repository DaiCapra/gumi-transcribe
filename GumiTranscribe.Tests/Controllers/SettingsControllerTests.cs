using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Controllers;

public class SettingsControllerTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IModelCatalog _catalog = Substitute.For<IModelCatalog>();
    private readonly IFolderOpener _folders = Substitute.For<IFolderOpener>();
    private readonly IStartupRegistration _startup = Substitute.For<IStartupRegistration>();
    private readonly SettingsController _controller;
    private AppSettings _saved = new() { ActiveModelId = "tiny" };

    public SettingsControllerTests()
    {
        _settings.Load().Returns(_ => _saved);
        _settings.Update(Arg.Any<Func<AppSettings, AppSettings>>())
            .Returns(call => _saved = call.Arg<Func<AppSettings, AppSettings>>()(_saved));
        _catalog.Models.Returns(
        [
            Model("tiny") with { Languages = ["en", "de"], DetectsLanguage = true },
            Model("cohere") with { Languages = ["fr", "en"] },
        ]);
        _controller = new SettingsController(
            _settings, _catalog, new AppPaths("C:\\data"), _folders, _startup, Substitute.For<IAppLog>());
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
        _saved = _saved with { ActiveModelId = "cohere" };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal("Auto (English)", state.Languages[0].Name);
    }

    [Fact]
    public async Task Lists_All_Without_Model()
    {
        _saved = _saved with { ActiveModelId = null };

        var state = await _controller.GetSettingsAsync();

        Assert.Equal(["en", "fr", "de"], state.Languages.Skip(1).Select(l => l.Code));
    }

    [Fact]
    public async Task Saves_Language()
    {
        await _controller.SetLanguageAsync("de");

        Assert.Equal("de", _saved.Language);
    }

    [Fact]
    public void Raises_On_Model_Change()
    {
        var raised = 0;
        _controller.LanguagesChanged += (_, _) => raised++;

        _settings.Changed += Raise.Event<Action<AppSettings>>(_saved with { ActiveModelId = "cohere" });
        _settings.Changed += Raise.Event<Action<AppSettings>>(_saved with { ActiveModelId = "cohere", UseGpu = false });

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Saves_Use_Gpu()
    {
        await _controller.SetUseGpuAsync(false);

        Assert.False(_saved.UseGpu);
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
    public async Task Saves_Minimize_To_Tray()
    {
        await _controller.SetMinimizeToTrayAsync(true);
        _settings.Changed += Raise.Event<Action<AppSettings>>(_saved);

        Assert.True(_saved.MinimizeToTray);
        Assert.True(_controller.MinimizeToTray);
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
        Assert.Equal("Javanese", SettingsController.LanguageName("jw"));
        Assert.Equal("xx", SettingsController.LanguageName("xx"));
    }

    private static ModelInfo Model(string id) => new(id, id, "", id + ".bin", new Uri("https://x/"), 1, "");
}
