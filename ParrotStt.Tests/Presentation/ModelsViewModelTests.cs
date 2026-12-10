using NSubstitute;
using ParrotStt.Controllers;
using ParrotStt.Presentation.Models;

namespace ParrotStt.Tests.Presentation;

public class ModelsViewModelTests
{
    private const long Size = 147_951_465;

    private readonly IModelsController _controller = Substitute.For<IModelsController>();

    [Fact]
    public void Lists_Rows()
    {
        _controller.GetModelsAsync().Returns(Models(State("tiny"), State("base")));

        var viewModel = Load();

        Assert.Equal(["tiny", "base"], viewModel.Rows.Select(r => r.Id));
    }

    [Fact]
    public void Filters_Rows()
    {
        _controller.GetModelsAsync().Returns(Models(State("tiny"), State("base")));
        var viewModel = Load();

        viewModel.SearchText = "tny";

        Assert.Equal(["tiny"], viewModel.Rows.Where(r => r.IsVisible).Select(r => r.Id));
    }

    [Fact]
    public void Shows_Paused_Progress()
    {
        var row = new ModelRowViewModel(State("base", downloaded: Size / 2));

        Assert.True(row.ShowProgress);
    }

    [Fact]
    public void Hides_Unstarted_Progress()
    {
        var row = new ModelRowViewModel(State("base"));

        Assert.False(row.ShowProgress);
    }

    [Fact]
    public void Shows_Size()
    {
        var row = new ModelRowViewModel(State("base"));

        Assert.Equal("141 MB", row.SizeText);
    }

    [Fact]
    public void Shows_Progress()
    {
        var row = new ModelRowViewModel(new ModelState("base", "Base", "", 1000, ModelStatus.Downloading, 250, null));

        Assert.Equal("25%", row.ProgressText);
    }

    [Fact]
    public void Offers_Resume()
    {
        var row = new ModelRowViewModel(State("base", downloaded: 1000));

        Assert.Equal("Resume", row.DownloadText);
    }

    [Fact]
    public async Task Downloads_Model()
    {
        var viewModel = WithModel(State("base"));

        await viewModel.DownloadCommand.ExecuteAsync(viewModel.Rows[0]);

        await _controller.Received().DownloadAsync("base");
    }

    [Fact]
    public void Sets_Active_Model()
    {
        var viewModel = WithModel(State("base", ModelStatus.Downloaded));

        viewModel.SetActiveCommand.Execute(viewModel.Rows[0]);

        _controller.Received().SetActiveAsync("base");
    }

    [Fact]
    public void Deletes_Model()
    {
        var viewModel = WithModel(State("base", ModelStatus.Downloaded));

        viewModel.DeleteCommand.Execute(viewModel.Rows[0]);

        _controller.Received().DeleteAsync("base");
    }

    [Fact]
    public void Refreshes_On_Change()
    {
        var viewModel = WithModel(State("base"));
        var row = viewModel.Rows[0];
        _controller.GetModelsAsync().Returns(Models(State("base", ModelStatus.Active)));

        _controller.Changed += Raise.Event();

        Assert.Same(row, viewModel.Rows[0]);
        Assert.True(row.IsActive);
    }

    private ModelsViewModel WithModel(ModelState state)
    {
        _controller.GetModelsAsync().Returns(Models(state));

        return Load();
    }

    private ModelsViewModel Load()
    {
        var viewModel = new ModelsViewModel(_controller);
        viewModel.LoadAsync().GetAwaiter().GetResult();

        return viewModel;
    }

    [Fact]
    public void Starts_Empty()
    {
        _controller.GetModelsAsync().Returns(Models(State("tiny")));

        var viewModel = new ModelsViewModel(_controller);

        Assert.Empty(viewModel.Rows);
        Assert.False(viewModel.IsLoaded);
    }

    private static IReadOnlyList<ModelState> Models(params ModelState[] states) => states;

    private static ModelState State(string id, ModelStatus status = ModelStatus.NotDownloaded, long downloaded = 0) =>
        new(id, id, "A model", Size, status, downloaded, null);
}
