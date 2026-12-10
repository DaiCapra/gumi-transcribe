using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Controllers;

public class ModelsControllerTests
{
    private static readonly ModelInfo _tiny = CreateModel("tiny");
    private static readonly ModelInfo _base = CreateModel("base");

    private readonly IModelStore _store = Substitute.For<IModelStore>();
    private readonly IModelDownloader _downloader = Substitute.For<IModelDownloader>();
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly ModelsController _controller;
    private AppSettings _saved = new();

    public ModelsControllerTests()
    {
        var catalog = Substitute.For<IModelCatalog>();
        catalog.Models.Returns([_tiny, _base]);
        _settings.Load().Returns(_ => _saved);
        _settings.When(s => s.Save(Arg.Any<AppSettings>())).Do(call => _saved = call.Arg<AppSettings>());
        _settings.Update(Arg.Any<Func<AppSettings, AppSettings>>())
            .Returns(call => _saved = call.Arg<Func<AppSettings, AppSettings>>()(_saved));
        _controller = new ModelsController(catalog, _store, _downloader, _settings, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Lists_Models()
    {
        var models = await _controller.GetModelsAsync();

        Assert.Equal(["tiny", "base"], models.Select(m => m.Id));
        Assert.All(models, m => Assert.Equal(ModelStatus.NotDownloaded, m.Status));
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

        Assert.Equal("tiny", _saved.ActiveModelId);
    }

    [Fact]
    public async Task Keeps_Existing_Active()
    {
        _store.IsDownloaded(_base).Returns(true);
        _saved = new AppSettings { ActiveModelId = "base" };

        await _controller.DownloadAsync("tiny");

        Assert.Equal("base", _saved.ActiveModelId);
    }

    [Fact]
    public async Task Clears_Active_On_Delete()
    {
        _store.IsDownloaded(_tiny).Returns(true);
        _saved = new AppSettings { ActiveModelId = "tiny" };

        await _controller.DeleteAsync("tiny");

        Assert.Null(_saved.ActiveModelId);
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

        Assert.Contains("corrupted", State("tiny").Error);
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

    private ModelState State(string id) =>
        _controller.GetModelsAsync().GetAwaiter().GetResult().Single(m => m.Id == id);

    private static ModelInfo CreateModel(string id) =>
        new(id, id, $"{id} model", $"ggml-{id}.bin", new Uri($"https://example.com/{id}"), 100, "hash");
}
