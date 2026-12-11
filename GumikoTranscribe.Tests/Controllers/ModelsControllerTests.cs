using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class ModelsControllerTests
{
    private static readonly ModelInfo _tiny = TestModels.Create("tiny");
    private static readonly ModelInfo _base = TestModels.Create("base");

    private readonly IModelStore _store = Substitute.For<IModelStore>();
    private readonly IModelDownloader _downloader = Substitute.For<IModelDownloader>();
    private readonly FakeSettings _settings = new();
    private readonly ModelsController _controller;

    public ModelsControllerTests()
    {
        _controller = new ModelsController(
            TestModels.Catalog(_tiny, _base), _store, _downloader, _settings.Store, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Lists_Models()
    {
        var models = await _controller.GetModelsAsync();

        Assert.Equal(["tiny", "base"], models.Select(m => m.Id));
        Assert.All(models, m => Assert.Equal(ModelStatus.NotDownloaded, m.Status));
    }

    [Fact]
    public void Credits_Each_Family_Once()
    {
        var origin = new ModelOrigin("Whisper", "OpenAI", "MIT", new Uri("https://example.com"));
        var catalog = TestModels.Catalog(_tiny with { Origin = origin }, _base with { Origin = origin });
        var controller = new ModelsController(catalog, _store, _downloader, _settings.Store, Substitute.For<IAppLog>());

        var credits = controller.GetCredits();

        Assert.Equal([new ModelCredit("Whisper", "OpenAI", "MIT", "https://example.com/")], credits);
    }

    [Fact]
    public async Task Sets_Active_Model()
    {
        _store.IsDownloaded(_tiny).Returns(true);

        await _controller.SetActiveAsync("tiny");

        Assert.Equal(ModelStatus.Active, State("tiny").Status);
    }

    [Fact]
    public async Task Rejects_Missing_Model()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _controller.SetActiveAsync("tiny"));
    }

    [Fact]
    public async Task Activates_First_Download()
    {
        await _controller.DownloadAsync("tiny");

        Assert.Equal("tiny", _settings.Saved.ActiveModelId);
    }

    [Fact]
    public async Task Keeps_Existing_Active()
    {
        _store.IsDownloaded(_base).Returns(true);
        _settings.Saved = new AppSettings { ActiveModelId = "base" };

        await _controller.DownloadAsync("tiny");

        Assert.Equal("base", _settings.Saved.ActiveModelId);
    }

    [Fact]
    public async Task Clears_Active_On_Delete()
    {
        _store.IsDownloaded(_tiny).Returns(true);
        _settings.Saved = new AppSettings { ActiveModelId = "tiny" };

        await _controller.DeleteAsync("tiny");

        Assert.Null(_settings.Saved.ActiveModelId);
    }

    [Fact]
    public async Task Blocks_Double_Download()
    {
        var finish = HoldDownload();
        var first = _controller.DownloadAsync("tiny");

        await _controller.DownloadAsync("tiny");
        finish.SetResult();
        await first;

        await _downloader.Received(1).DownloadAsync(_tiny, Arg.Any<IProgress<DownloadProgress>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reports_Download_Error()
    {
        HoldDownload().SetException(new ModelChecksumException("bad hash"));

        await _controller.DownloadAsync("tiny");

        Assert.Equal(Strings.Models_DownloadCorrupted, State("tiny").Error);
    }

    [Fact]
    public async Task Cancels_Download()
    {
        HoldDownload();
        var download = _controller.DownloadAsync("tiny");

        _controller.CancelDownload("tiny");
        await download;

        Assert.Equal(ModelStatus.NotDownloaded, State("tiny").Status);
        Assert.Null(State("tiny").Error);
    }

    [Fact]
    public async Task Deletes_After_Cancel()
    {
        HoldDownload();
        var download = _controller.DownloadAsync("tiny");

        await _controller.DeleteAsync("tiny");
        await download;

        _store.Received(1).Delete(_tiny);
    }

    [Fact]
    public async Task Remembers_Running_Download()
    {
        var finish = HoldDownload();
        var download = _controller.DownloadAsync("tiny");

        await WaitUntil(() => _settings.Saved.DownloadingModelIds.Contains("tiny"));
        finish.SetResult();
        await download;

        Assert.Empty(_settings.Saved.DownloadingModelIds);
    }

    [Fact]
    public async Task Forgets_Cancelled_Download()
    {
        HoldDownload();
        var download = _controller.DownloadAsync("tiny");

        _controller.CancelDownload("tiny");
        await download;

        Assert.Empty(_settings.Saved.DownloadingModelIds);
    }

    [Fact]
    public async Task Resumes_On_Start()
    {
        _settings.Saved = new AppSettings { DownloadingModelIds = ["base"] };

        _controller.ResumeDownloads();

        await WaitUntil(() => _settings.Saved.DownloadingModelIds.Count == 0);
        await _downloader.Received(1).DownloadAsync(_base, Arg.Any<IProgress<DownloadProgress>>(), Arg.Any<CancellationToken>());
        await _downloader.DidNotReceive().DownloadAsync(_tiny, Arg.Any<IProgress<DownloadProgress>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Drops_Unknown_Resume()
    {
        _settings.Saved = new AppSettings { DownloadingModelIds = ["gone"] };

        _controller.ResumeDownloads();

        Assert.Empty(_settings.Saved.DownloadingModelIds);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    private TaskCompletionSource HoldDownload()
    {
        var finish = new TaskCompletionSource();
        _downloader
            .DownloadAsync(Arg.Any<ModelInfo>(), Arg.Any<IProgress<DownloadProgress>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<CancellationToken>().Register(() => finish.TrySetCanceled());
                return finish.Task;
            });
        return finish;
    }

    [Fact]
    public async Task Remembers_Filters()
    {
        await _controller.SetFiltersAsync(new ModelFilters("sv", HardwareFilter.Gpu));

        Assert.Equal(new ModelFilters("sv", HardwareFilter.Gpu), await _controller.GetFiltersAsync());
    }

    [Fact]
    public async Task Filters_Start_Empty()
    {
        Assert.Equal(new ModelFilters(null, HardwareFilter.All), await _controller.GetFiltersAsync());
    }

    [Fact]
    public async Task Remembers_Sort()
    {
        await _controller.SetSortAsync(new ModelSort(ModelSortColumn.Size, false));

        Assert.Equal(new ModelSort(ModelSortColumn.Size, false), await _controller.GetSortAsync());
    }

    [Fact]
    public async Task Sort_Starts_By_Status()
    {
        Assert.Equal(new ModelSort(ModelSortColumn.Status, true), await _controller.GetSortAsync());
    }

    [Fact]
    public void Marks_Gpu_Models()
    {
        _settings.Saved = new AppSettings { GpuModelIds = ["base"] };

        Assert.False(State("tiny").RanOnGpu);
        Assert.True(State("base").RanOnGpu);
    }

    [Fact]
    public void Refreshes_On_New_Gpu_Model()
    {
        var raised = false;
        _controller.Changed += (_, _) => raised = true;
        _settings.Saved = new AppSettings { GpuModelIds = ["tiny"] };

        _settings.RaiseChanged();

        Assert.True(raised);
    }

    [Fact]
    public async Task Stars_Favorite()
    {
        await _controller.SetFavoriteAsync("base", true);

        Assert.True(State("base").IsFavorite);
        Assert.False(State("tiny").IsFavorite);
    }

    [Fact]
    public async Task Unstars_Favorite()
    {
        _settings.Saved = new AppSettings { FavoriteModelIds = ["base"] };

        await _controller.SetFavoriteAsync("base", false);

        Assert.Empty(_settings.Saved.FavoriteModelIds);
    }

    private ModelState State(string id) =>
        _controller.GetModelsAsync().GetAwaiter().GetResult().Single(m => m.Id == id);
}
