using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Models;

namespace GumikoTranscribe.Tests.Presentation;

public class ModelsViewModelTests
{
    private const long Size = 147_951_465;

    private readonly IModelsController _controller = Substitute.For<IModelsController>();
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();

    public ModelsViewModelTests()
    {
        _controller.GetFiltersAsync().Returns(new ModelFilters(null, HardwareFilter.All));
        _controller.GetSortAsync().Returns(new ModelSort(ModelSortColumn.Status, true));
    }

    [Fact]
    public void Starts_Empty()
    {
        var viewModel = new ModelsViewModel(_controller, _dictation);

        Assert.Empty(viewModel.Rows);
        Assert.False(viewModel.IsLoaded);
    }

    [Fact]
    public void Lists_Rows()
    {
        var viewModel = Load(State("tiny"), State("base"));

        Assert.Equal(["tiny", "base"], viewModel.Rows.Select(r => r.Id));
    }

    [Fact]
    public void Filters_Rows()
    {
        var viewModel = Load(State("tiny"), State("base"));

        viewModel.SearchText = "tny";

        Assert.Equal(["tiny"], viewModel.Rows.Where(r => r.IsVisible).Select(r => r.Id));
    }

    [Fact]
    public void Filters_Gpu_Models()
    {
        var viewModel = Load(State("tiny"), State("base") with { RanOnGpu = true });

        viewModel.Hardware = HardwareFilter.Gpu;

        Assert.Equal(["base"], viewModel.Rows.Where(r => r.IsVisible).Select(r => r.Id));
    }

    [Fact]
    public void Filters_Gpu_Before_Download()
    {
        var viewModel = Load(State("tiny"), State("base") with { RunsOnGpu = true });

        viewModel.Hardware = HardwareFilter.Gpu;

        Assert.Equal(["base"], viewModel.Rows.Where(r => r.IsVisible).Select(r => r.Id));
    }

    [Fact]
    public void Deletes_Partial_Downloads()
    {
        var viewModel = Load(
            State("tiny"),
            State("base", ModelStatus.Downloading, 10),
            State("small", ModelStatus.NotDownloaded, 10));

        Assert.Equal(["base", "small"], viewModel.Rows.Where(r => r.CanDelete).Select(r => r.Id).Order());
    }

    [Fact]
    public void Badges_Gpu_Before_Download()
    {
        var viewModel = Load(State("tiny"), State("base") with { RunsOnGpu = true });

        Assert.Equal([false, true], viewModel.Rows.Select(r => r.ShowGpuBadge));
    }

    [Fact]
    public void Filters_Cpu_Only_Models()
    {
        var viewModel = Load(State("tiny"), State("base") with { RanOnGpu = true });

        viewModel.Hardware = HardwareFilter.CpuOnly;

        Assert.Equal(["tiny"], viewModel.Rows.Where(r => r.IsVisible).Select(r => r.Id));
    }

    [Fact]
    public void Restores_Filters()
    {
        _controller.GetFiltersAsync().Returns(new ModelFilters("sv", HardwareFilter.Gpu));

        var viewModel = Load(State("a") with { Languages = ["sv"] });

        Assert.Equal("sv", viewModel.SelectedLanguage);
        Assert.Equal("sv", viewModel.LanguagePicker.SelectedKey);
        Assert.Equal(HardwareFilter.Gpu, viewModel.Hardware);
    }

    [Fact]
    public void Drops_Missing_Language()
    {
        _controller.GetFiltersAsync().Returns(new ModelFilters("sv", HardwareFilter.All));

        var viewModel = Load(State("a") with { Languages = ["en"] });

        Assert.Null(viewModel.SelectedLanguage);
    }

    [Fact]
    public void Saves_Filters()
    {
        var viewModel = Load(State("tiny"));

        viewModel.Hardware = HardwareFilter.CpuOnly;

        _controller.Received(1).SetFiltersAsync(new ModelFilters(null, HardwareFilter.CpuOnly));
    }

    [Fact]
    public void Restoring_Does_Not_Save()
    {
        _controller.GetFiltersAsync().Returns(new ModelFilters(null, HardwareFilter.Gpu));

        Load(State("tiny"));

        _controller.DidNotReceive().SetFiltersAsync(Arg.Any<ModelFilters>());
    }

    [Fact]
    public void Sorts_By_Size()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Size);

        Assert.Equal(["small", "big", "huge"], Ids(viewModel));
    }

    [Fact]
    public void Reverses_Sort()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Size);
        viewModel.SortCommand.Execute(ModelSortColumn.Size);

        Assert.Equal(["huge", "big", "small"], Ids(viewModel));
    }

    [Fact]
    public void Sorts_Fastest_First()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Speed);

        Assert.Equal(["small", "big", "huge"], Ids(viewModel));
    }

    [Fact]
    public void Sorts_Most_Accurate_First()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Accuracy);

        Assert.Equal(["huge", "big", "small"], Ids(viewModel));
    }

    [Fact]
    public void Keeps_Sort_On_Refresh()
    {
        var viewModel = Sortable();
        viewModel.SortCommand.Execute(ModelSortColumn.Size);

        _controller.Changed += Raise.Event();

        Assert.Equal(["small", "big", "huge"], Ids(viewModel));
    }

    [Fact]
    public void Marks_Sorted_Column()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Size);

        Assert.Equal("SIZE ▲", viewModel.SizeHeader);
        Assert.Equal("NAME", viewModel.NameHeader);
    }

    [Fact]
    public void Restores_Sort()
    {
        _controller.GetSortAsync().Returns(new ModelSort(ModelSortColumn.Size, false));

        var viewModel = Sortable();

        Assert.Equal(["small", "big", "huge"], Ids(viewModel));
        _controller.DidNotReceive().SetSortAsync(Arg.Any<ModelSort>());
    }

    [Fact]
    public void Saves_Sort()
    {
        var viewModel = Sortable();

        viewModel.SortCommand.Execute(ModelSortColumn.Size);

        _controller.Received(1).SetSortAsync(new ModelSort(ModelSortColumn.Size, false));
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

    [Theory]
    [InlineData(0, 0)]
    [InlineData(40, 2)]
    [InlineData(70, 3)]
    [InlineData(80, 4)]
    public void Shows_Accuracy_Bars(int score, int expected)
    {
        var row = new ModelRowViewModel(State("base") with { AccuracyScore = score });

        Assert.Equal(expected, row.AccuracyLevel);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 1)]
    [InlineData(60, 3)]
    [InlineData(90, 4)]
    public void Shows_Speed_Bars(int score, int expected)
    {
        var row = new ModelRowViewModel(State("base") with { SpeedScore = score });

        Assert.Equal(expected, row.SpeedLevel);
    }

    [Fact]
    public void Shows_Large_Sizes_In_Gigabytes()
    {
        var row = new ModelRowViewModel(State("base") with { SizeBytes = 1624555275 });

        Assert.Equal($"{1.5:0.0} GB", row.SizeText);
    }

    [Fact]
    public void Shows_Multilingual()
    {
        var row = new ModelRowViewModel(State("base") with { Languages = ["sv", "en", "jw"] });

        Assert.Equal("Multilingual", row.LanguagesText);
        Assert.Equal(["English", "Basa Jawa", "Svenska"], row.LanguageNames);
    }

    [Fact]
    public void Finds_Language()
    {
        var row = new ModelRowViewModel(State("base") with { Languages = ["sv", "en", "jw"] });

        row.LanguageSearch = "sven";

        Assert.Equal(["Svenska"], row.ShownLanguageNames);
    }

    [Fact]
    public void Finds_Language_In_English()
    {
        var row = new ModelRowViewModel(State("base") with { Languages = ["sv", "en", "jw"] });

        row.LanguageSearch = "javanese";

        Assert.Equal(["Basa Jawa"], row.ShownLanguageNames);
    }

    [Fact]
    public void Shows_English_Only()
    {
        var row = new ModelRowViewModel(State("base"));

        Assert.Equal("English only", row.LanguagesText);
    }

    [Fact]
    public async Task Downloads_Model()
    {
        var viewModel = Load(State("base"));

        await viewModel.DownloadCommand.ExecuteAsync(viewModel.Rows[0]);

        await _controller.Received().DownloadAsync("base");
    }

    [Fact]
    public void Sets_Active_Model()
    {
        var viewModel = Load(State("base", ModelStatus.Downloaded));

        viewModel.SetActiveCommand.Execute(viewModel.Rows[0]);

        _controller.Received().SetActiveAsync("base");
    }

    [Fact]
    public async Task Row_Click_Downloads()
    {
        var viewModel = Load(State("base"));

        await viewModel.ClickRowCommand.ExecuteAsync(viewModel.Rows[0]);

        await _controller.Received().DownloadAsync("base");
    }

    [Fact]
    public async Task Row_Click_Activates()
    {
        var viewModel = Load(State("base", ModelStatus.Downloaded));

        await viewModel.ClickRowCommand.ExecuteAsync(viewModel.Rows[0]);

        await _controller.Received().SetActiveAsync("base");
    }

    [Fact]
    public void Downloading_Row_Ignores_Click()
    {
        var viewModel = Load(State("base", ModelStatus.Downloading));

        Assert.False(viewModel.ClickRowCommand.CanExecute(viewModel.Rows[0]));
    }

    [Fact]
    public void Cannot_Set_Active_Model_Twice()
    {
        var viewModel = Load(State("base", ModelStatus.Active));

        Assert.False(viewModel.SetActiveCommand.CanExecute(viewModel.Rows[0]));
    }

    [Fact]
    public void Shows_Switching()
    {
        var viewModel = Load(State("base", ModelStatus.Active));

        _dictation.LoadingModelId.Returns("base");
        _dictation.LoadingChanged += Raise.Event<Action>();

        Assert.True(viewModel.Rows[0].IsSwitching);
        Assert.False(viewModel.Rows[0].ShowCheck);
    }

    [Fact]
    public void Sorts_By_Status_First()
    {
        var viewModel = Load(State("a"), State("b", ModelStatus.Active));

        Assert.Equal(["b", "a"], viewModel.Rows.Select(row => row.Id));
    }

    [Fact]
    public void Reverses_Status_Sort()
    {
        var viewModel = Load(State("a"), State("b", ModelStatus.Downloaded), State("c", ModelStatus.Active));

        viewModel.SortCommand.Execute(ModelSortColumn.Status);

        Assert.Equal(["a", "b", "c"], viewModel.Rows.Select(row => row.Id));
    }

    [Fact]
    public void Sorts_Favorites_First()
    {
        var viewModel = Load(State("a"), State("b") with { IsFavorite = true });

        viewModel.SortCommand.Execute(ModelSortColumn.Favorite);

        Assert.Equal(["b", "a"], Ids(viewModel));
    }

    [Fact]
    public void Toggles_Favorite()
    {
        var viewModel = Load(State("a"));

        viewModel.ToggleFavoriteCommand.Execute(viewModel.Rows[0]);

        _controller.Received().SetFavoriteAsync("a", true);
    }

    [Fact]
    public void Lists_English_First()
    {
        var viewModel = Load(State("a") with { Languages = ["sv", "en", "af"] });

        Assert.Equal([null, "en", "af", "sv"], viewModel.LanguagePicker.Options.Select(o => o.Key));
    }

    [Fact]
    public void Divides_After_English_Unless_Searching()
    {
        var viewModel = Load(State("a") with { Languages = ["sv", "en", "af"] });

        Assert.Equal([false, true, false, false], viewModel.LanguagePicker.Options.Select(o => o.ShowsDivider));

        viewModel.LanguagePicker.Search = "e";

        Assert.All(viewModel.LanguagePicker.Options, o => Assert.False(o.ShowsDivider));
    }

    [Fact]
    public void Searches_Languages()
    {
        var viewModel = Load(State("a") with { Languages = ["sv", "en", "af"] });

        viewModel.LanguagePicker.Search = "swe";

        Assert.Equal(["Svenska"], viewModel.LanguagePicker.Options.Select(o => o.Name));
    }

    [Fact]
    public void Searches_Native_Names()
    {
        var viewModel = Load(State("a") with { Languages = ["sv", "en", "af"] });

        viewModel.LanguagePicker.Search = "svenska";

        Assert.Equal(["sv"], viewModel.LanguagePicker.Options.Select(o => o.Key));
    }

    [Fact]
    public void Filters_By_Language()
    {
        var viewModel = Load(State("a") with { Languages = ["sv", "en"] }, State("b"));

        viewModel.LanguagePicker.PickCommand.Execute(viewModel.LanguagePicker.Options.Single(o => o.Key == "sv"));

        Assert.Equal([true, false], viewModel.Rows.Select(row => row.IsVisible));
        Assert.False(viewModel.LanguagePicker.IsOpen);
    }

    [Fact]
    public void Deletes_Model()
    {
        var viewModel = Load(State("base", ModelStatus.Downloaded));

        viewModel.DeleteCommand.Execute(viewModel.Rows[0]);

        _controller.Received().DeleteAsync("base");
    }

    [Fact]
    public void Refreshes_On_Change()
    {
        var viewModel = Load(State("base"));
        var row = viewModel.Rows[0];
        _controller.GetModelsAsync().Returns(new[] { State("base", ModelStatus.Active) });

        _controller.Changed += Raise.Event();

        Assert.Same(row, viewModel.Rows[0]);
        Assert.True(row.IsActive);
    }

    // Catalog order is deliberately not sorted by any column.
    private ModelsViewModel Sortable() => Load(
        Scored("big", 500, speed: 60, accuracy: 70),
        Scored("huge", 1500, speed: 30, accuracy: 90),
        Scored("small", 100, speed: 90, accuracy: 40));

    private static IEnumerable<string> Ids(ModelsViewModel viewModel) => viewModel.Rows.Select(r => r.Id);

    private static ModelState Scored(string id, long size, int speed, int accuracy) =>
        new(id, id, "A model", size, ModelStatus.NotDownloaded, 0, null, speed, accuracy);

    private ModelsViewModel Load(params ModelState[] states)
    {
        _controller.GetModelsAsync().Returns(states);
        var viewModel = new ModelsViewModel(_controller, _dictation);
        viewModel.LoadAsync().GetAwaiter().GetResult();

        return viewModel;
    }

    private static ModelState State(string id, ModelStatus status = ModelStatus.NotDownloaded, long downloaded = 0) =>
        new(id, id, "A model", Size, status, downloaded, null);
}
