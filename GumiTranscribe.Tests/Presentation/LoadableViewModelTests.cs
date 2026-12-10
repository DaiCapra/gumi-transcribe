using GumiTranscribe.Presentation;

namespace GumiTranscribe.Tests.Presentation;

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

    private sealed class FakeViewModel : LoadableViewModel
    {
        public TaskCompletionSource Content { get; set; } = new();

        public int Loads { get; private set; }

        protected override Task LoadContentAsync()
        {
            Loads++;

            return Content.Task;
        }
    }
}
