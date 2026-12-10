using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class UpdateControllerTests
{
    private readonly IAppUpdater _updater = Substitute.For<IAppUpdater>();
    private readonly FakeTimeProvider _time = new();
    private readonly UpdateController _controller;

    public UpdateControllerTests()
    {
        _updater.IsInstalled.Returns(true);
        _controller = new UpdateController(_updater, Substitute.For<IAppLog>(), _time);
    }

    [Fact]
    public async Task Finds_New_Version()
    {
        _updater.CheckAsync().Returns("1.2.0");

        await _controller.CheckAsync();

        Assert.Equal(new UpdateState(UpdateStatus.Available, "1.2.0"), _controller.State);
    }

    [Fact]
    public async Task Stays_Up_To_Date()
    {
        _updater.CheckAsync().Returns((string?)null);

        await _controller.CheckAsync();

        Assert.Equal(UpdateStatus.UpToDate, _controller.State.Status);
    }

    [Fact]
    public async Task Skips_Uninstalled_Copy()
    {
        _updater.IsInstalled.Returns(false);

        await _controller.CheckAsync();

        await _updater.DidNotReceive().CheckAsync();
    }

    [Fact]
    public async Task Reports_Up_To_Date()
    {
        _updater.CheckAsync().Returns((string?)null);

        Assert.Equal(UpdateCheck.UpToDate, await _controller.CheckAsync());
    }

    [Fact]
    public async Task Reports_Failed_Check()
    {
        _updater.CheckAsync().ThrowsAsync(new HttpRequestException("offline"));

        Assert.Equal(UpdateCheck.Failed, await _controller.CheckAsync());
    }

    [Fact]
    public async Task Survives_Failed_Check()
    {
        _updater.CheckAsync().ThrowsAsync(new HttpRequestException("offline"));

        await _controller.CheckAsync();

        Assert.Equal(UpdateStatus.UpToDate, _controller.State.Status);
    }

    [Fact]
    public async Task Installs_On_Exit()
    {
        _updater.CheckAsync().Returns("1.2.0");
        await _controller.CheckAsync();

        Assert.True(await _controller.UpdateAsync());
        _updater.Received().InstallOnExit();
    }

    [Fact]
    public async Task Reports_Failed_Download()
    {
        _updater.CheckAsync().Returns("1.2.0");
        _updater.DownloadAsync(Arg.Any<Action<int>>()).ThrowsAsync(new HttpRequestException("offline"));
        await _controller.CheckAsync();

        Assert.False(await _controller.UpdateAsync());
        Assert.Equal(new UpdateState(UpdateStatus.Failed, "1.2.0"), _controller.State);
    }

    [Fact]
    public async Task Ignores_Update_Without_Version()
    {
        Assert.False(await _controller.UpdateAsync());
        await _updater.DidNotReceive().DownloadAsync(Arg.Any<Action<int>>());
    }

    [Fact]
    public async Task Checks_Again_Later()
    {
        var checks = 0;
        var checkedAgain = new TaskCompletionSource();
        _updater.CheckAsync().Returns(_ =>
        {
            if (++checks == 2)
            {
                checkedAgain.SetResult();
            }

            return (string?)null;
        });

        _controller.StartChecking();
        _time.Advance(UpdateController.CheckInterval);

        // The timer's tick continues on the thread pool.
        await checkedAgain.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Stops_Checking_On_Dispose()
    {
        _controller.StartChecking();
        _controller.Dispose();
        _time.Advance(UpdateController.CheckInterval);

        await _updater.Received(1).CheckAsync();
    }

    [Fact]
    public async Task Skips_Check_While_Downloading()
    {
        var download = new TaskCompletionSource();
        _updater.CheckAsync().Returns("1.2.0");
        _updater.DownloadAsync(Arg.Any<Action<int>>()).Returns(download.Task);
        await _controller.CheckAsync();
        var updating = _controller.UpdateAsync();

        await _controller.CheckAsync();

        await _updater.Received(1).CheckAsync();
        download.SetResult();
        await updating;
    }
}
