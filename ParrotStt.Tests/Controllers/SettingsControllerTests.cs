using NSubstitute;
using ParrotStt.Controllers;
using ParrotStt.Data;

namespace ParrotStt.Tests.Controllers;

public class SettingsControllerTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IFolderOpener _folders = Substitute.For<IFolderOpener>();
    private readonly SettingsController _controller;
    private AppSettings _saved = new() { ActiveModelId = "tiny" };

    public SettingsControllerTests()
    {
        _settings.Load().Returns(_ => _saved);
        _settings.Update(Arg.Any<Func<AppSettings, AppSettings>>())
            .Returns(call => _saved = call.Arg<Func<AppSettings, AppSettings>>()(_saved));
        _controller = new SettingsController(_settings, new AppPaths("C:\\data"), _folders, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Lists_Settings()
    {
        var state = await _controller.GetSettingsAsync();

        Assert.Equal(ModelRepository.Default, state.ModelRepository);
        Assert.Equal("C:\\data", state.DataFolder);
    }

    [Fact]
    public async Task Saves_Repository()
    {
        Assert.True(await _controller.TrySetModelRepositoryAsync(" me/mirror "));

        Assert.Equal(new AppSettings { ActiveModelId = "tiny", ModelRepository = "me/mirror" }, _saved);
    }

    [Fact]
    public async Task Opens_Data_Folder()
    {
        await _controller.OpenDataFolderAsync();

        _folders.Received(1).Open("C:\\data");
    }

    [Fact]
    public async Task Rejects_Bad_Repository()
    {
        Assert.False(await _controller.TrySetModelRepositoryAsync("not a repo"));

        _settings.DidNotReceive().Update(Arg.Any<Func<AppSettings, AppSettings>>());
    }
}
