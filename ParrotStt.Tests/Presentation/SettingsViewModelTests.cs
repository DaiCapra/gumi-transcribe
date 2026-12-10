using NSubstitute;
using ParrotStt.Controllers;
using ParrotStt.Presentation.Settings;

namespace ParrotStt.Tests.Presentation;

public class SettingsViewModelTests
{
    private readonly ISettingsController _controller = Substitute.For<ISettingsController>();
    private readonly SettingsViewModel _viewModel;

    public SettingsViewModelTests()
    {
        _controller.GetSettings().Returns(new SettingsState("me/mirror", "owner/default", "C:\\data"));
        _controller.TrySetModelRepository(Arg.Any<string>()).Returns(true);
        _viewModel = new SettingsViewModel(_controller);
    }

    [Fact]
    public void Shows_Settings()
    {
        Assert.Equal("me/mirror", _viewModel.ModelRepository);
        Assert.Equal("C:\\data", _viewModel.DataFolder);
    }

    [Fact]
    public void Saves_Repository()
    {
        _viewModel.SaveCommand.Execute(null);

        _controller.Received(1).TrySetModelRepository("me/mirror");
        Assert.Equal("Saved.", _viewModel.Message);
    }

    [Fact]
    public void Shows_Error()
    {
        _controller.TrySetModelRepository(Arg.Any<string>()).Returns(false);

        _viewModel.SaveCommand.Execute(null);

        Assert.NotNull(_viewModel.Error);
        Assert.Null(_viewModel.Message);
    }

    [Fact]
    public void Opens_Data_Folder()
    {
        _viewModel.OpenDataFolderCommand.Execute(null);

        _controller.Received(1).OpenDataFolder();
    }

    [Fact]
    public void Resets_Repository()
    {
        _viewModel.ResetCommand.Execute(null);

        _controller.Received(1).TrySetModelRepository("owner/default");
    }
}
