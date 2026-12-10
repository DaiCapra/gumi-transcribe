using NSubstitute;
using ParrotStt.Controllers;
using ParrotStt.Data;

namespace ParrotStt.Tests.Controllers;

public class SettingsControllerTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IFolderOpener _folders = Substitute.For<IFolderOpener>();
    private readonly SettingsController _controller;

    public SettingsControllerTests()
    {
        _settings.Load().Returns(new AppSettings { ActiveModelId = "tiny" });
        _controller = new SettingsController(_settings, new AppPaths("C:\\data"), _folders, Substitute.For<IAppLog>());
    }

    [Fact]
    public void Lists_Settings()
    {
        var state = _controller.GetSettings();

        Assert.Equal(ModelRepository.Default, state.ModelRepository);
        Assert.Equal("C:\\data", state.DataFolder);
    }

    [Fact]
    public void Saves_Repository()
    {
        Assert.True(_controller.TrySetModelRepository(" me/mirror "));

        _settings.Received(1).Save(new AppSettings { ActiveModelId = "tiny", ModelRepository = "me/mirror" });
    }

    [Fact]
    public void Opens_Data_Folder()
    {
        _controller.OpenDataFolder();

        _folders.Received(1).Open("C:\\data");
    }

    [Fact]
    public void Rejects_Bad_Repository()
    {
        Assert.False(_controller.TrySetModelRepository("not a repo"));

        _settings.DidNotReceive().Save(Arg.Any<AppSettings>());
    }
}
