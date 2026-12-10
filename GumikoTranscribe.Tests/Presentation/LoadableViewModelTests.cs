using GumikoTranscribe.Presentation;

namespace GumikoTranscribe.Tests.Presentation;

public class LoadableViewModelTests
{
    private readonly FakeViewModel _viewModel = new();

    [Fact]
    public void Shows_Spinner_While_Loading()
    {
        var load = _viewModel.LoadAsync();

        Assert.True(_viewModel.IsLoading);
        Assert.False(_viewModel.IsLoaded);
        Assert.False(load.IsCompleted);
    }

    [Fact]
    public async Task Shows_Content_When_Loaded()
    {
        var load = _viewModel.LoadAsync();

        _viewModel.Content.SetResult();
        await load;

        Assert.False(_viewModel.IsLoading);
        Assert.True(_viewModel.IsLoaded);
    }

    [Fact]
    public void Loads_Once()
    {
        _viewModel.LoadAsync();
        _viewModel.LoadAsync();

        Assert.Equal(1, _viewModel.Loads);
    }

    [Fact]
    public async Task Retries_After_Failure()
    {
        var load = _viewModel.LoadAsync();
        _viewModel.Content.SetException(new InvalidOperationException());
        await Assert.ThrowsAsync<InvalidOperationException>(() => load);

        _viewModel.Content = new TaskCompletionSource();
        _ = _viewModel.LoadAsync();

        Assert.Equal(2, _viewModel.Loads);
    }

    [Fact]
    public void Skips_Save_While_Showing()
    {
        var saves = 0;

        _viewModel.Show(() => _viewModel.Change(() => saves++));

        Assert.Equal(0, saves);
    }

    [Fact]
    public void Saves_User_Change()
    {
        var saves = 0;

        _viewModel.Change(() => saves++);

        Assert.Equal(1, saves);
    }

    [Fact]
    public void Skips_Refresh_Before_Load()
    {
        var refreshes = 0;

        _viewModel.Refresh(() => refreshes++);

        Assert.Equal(0, refreshes);
    }

    [Fact]
    public async Task Refreshes_After_Load()
    {
        var refreshes = 0;
        _viewModel.Content.SetResult();
        await _viewModel.LoadAsync();

        _viewModel.Refresh(() => refreshes++);

        Assert.Equal(1, refreshes);
    }

    [Fact]
    public void Runs_Inline_Without_Context()
    {
        var ran = false;

        _viewModel.Run(() => ran = true);

        Assert.True(ran);
    }

    private sealed class FakeViewModel : LoadableViewModel
    {
        public TaskCompletionSource Content { get; set; } = new();

        public int Loads { get; private set; }

        public void Show(Action show) => ShowSaved(show);

        public void Change(Action save) => Save(() =>
        {
            save();
            return Task.CompletedTask;
        });

        public void Run(Action action) => OnUiThread(action);

        public void Refresh(Action refresh) => RefreshWhenLoaded(() =>
        {
            refresh();
            return Task.CompletedTask;
        });

        protected override Task LoadContentAsync()
        {
            Loads++;

            return Content.Task;
        }
    }
}
