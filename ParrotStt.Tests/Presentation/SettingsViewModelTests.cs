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
        _controller.GetSettingsAsync().Returns(new SettingsState("me/mirror", "owner/default", "C:\\data"));
        _controller.TrySetModelRepositoryAsync(Arg.Any<string>()).Returns(true);
        _viewModel = new SettingsViewModel(_controller);
        _viewModel.LoadAsync().GetAwaiter().GetResult();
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
        _viewModel.ModelRepository = "other/mirror";

        _viewModel.SaveCommand.Execute(null);

        _controller.Received(1).TrySetModelRepositoryAsync("other/mirror");
    }

    [Fact]
    public void Skips_Unchanged_Repository()
    {
        _viewModel.SaveCommand.Execute(null);

        _controller.DidNotReceive().TrySetModelRepositoryAsync(Arg.Any<string>());
    }

    [Fact]
    public void Shows_Error()
    {
        _controller.TrySetModelRepositoryAsync(Arg.Any<string>()).Returns(false);
        _viewModel.ModelRepository = "not a repo";

        _viewModel.SaveCommand.Execute(null);

        Assert.NotNull(_viewModel.Error);
    }

    [Fact]
    public void Opens_Data_Folder()
    {
        _viewModel.OpenDataFolderCommand.Execute(null);

        _controller.Received(1).OpenDataFolderAsync();
    }

    [Fact]
    public void Resets_Repository()
    {
        _viewModel.ResetCommand.Execute(null);

        _controller.Received(1).TrySetModelRepositoryAsync("owner/default");
    }
}
