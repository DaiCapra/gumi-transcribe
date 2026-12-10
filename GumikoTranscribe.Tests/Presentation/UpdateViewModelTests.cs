using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Update;

namespace GumikoTranscribe.Tests.Presentation;

public class UpdateViewModelTests
{
    private readonly IUpdateController _controller = Substitute.For<IUpdateController>();

    public UpdateViewModelTests() => _controller.State.Returns(new UpdateState(UpdateStatus.UpToDate));

    [Fact]
    public async Task Says_Latest_Version()
    {
        _controller.CanUpdate.Returns(true);
        _controller.CheckAsync().Returns(UpdateCheck.UpToDate);
        var viewModel = new UpdateViewModel(_controller);

        await viewModel.CheckCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Update_Latest, viewModel.CheckResult);
    }

    [Fact]
    public void Cannot_Check_Uninstalled()
    {
        var viewModel = new UpdateViewModel(_controller);

        Assert.False(viewModel.CheckCommand.CanExecute(null));
        Assert.Equal(Strings.Update_NotInstalled, viewModel.CheckResult);
    }

    [Fact]
    public void Hidden_When_Up_To_Date()
    {
        var viewModel = new UpdateViewModel(_controller);

        Assert.False(viewModel.IsVisible);
    }

    [Fact]
    public void Shows_New_Version()
    {
        var viewModel = new UpdateViewModel(_controller);

        Show(new UpdateState(UpdateStatus.Available, "1.2.0"));

        Assert.True(viewModel.IsVisible);
        Assert.Equal(string.Format(Strings.Update_Button, "1.2.0"), viewModel.Text);
    }

    [Fact]
    public void Shows_Download_Progress()
    {
        var viewModel = new UpdateViewModel(_controller);

        Show(new UpdateState(UpdateStatus.Downloading, "1.2.0", 40));

        Assert.Equal(string.Format(Strings.Update_Downloading, 40), viewModel.Text);
        Assert.False(viewModel.UpdateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Requests_Restart()
    {
        var viewModel = new UpdateViewModel(_controller);
        var requested = false;
        viewModel.RestartRequested += () => requested = true;
        _controller.UpdateAsync().Returns(true);

        await viewModel.UpdateCommand.ExecuteAsync(null);

        Assert.True(requested);
    }

    private void Show(UpdateState state)
    {
        _controller.State.Returns(state);
        _controller.Changed += Raise.Event<Action>();
    }
}
