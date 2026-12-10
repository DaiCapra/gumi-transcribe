using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.History;

namespace GumikoTranscribe.Tests.Presentation;

public class HistoryViewModelTests
{
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();
    private readonly IHistoryController _history = Substitute.For<IHistoryController>();
    private readonly HistoryViewModel _viewModel;

    public HistoryViewModelTests()
    {
        _dictation.State.Returns(new DictationState(DictationStatus.Idle));
        _history.GetAsync().Returns(new HistoryState(true, 1000, [Saved("a"), Saved("b")]));
        _viewModel = new HistoryViewModel(_dictation, _history, Substitute.For<IWordsController>());
        _viewModel.LoadAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void Shows_Saved_Transcripts()
    {
        Assert.True(_viewModel.SaveHistory);
        Assert.Equal(["a", "b"], _viewModel.Items.Select(i => i.Id));
        _history.DidNotReceive().SetEnabledAsync(Arg.Any<bool>());
    }

    [Fact]
    public void Saves_Switch()
    {
        _viewModel.SaveHistory = false;

        _history.Received(1).SetEnabledAsync(false);
    }

    [Fact]
    public void Offers_All_Option()
    {
        Assert.Equal([100, 500, 1000, 10000, 0], _viewModel.LimitOptions.Select(o => o.Value));
    }

    [Fact]
    public void Keeps_Custom_Limit()
    {
        _history.GetAsync().Returns(new HistoryState(true, 250, []));

        _history.Changed += Raise.Event<Action>();

        Assert.Contains(250, _viewModel.LimitOptions.Select(o => o.Value));
    }

    [Fact]
    public void Saves_Limit()
    {
        _viewModel.HistoryLimit = 0;

        _history.Received(1).SetLimitAsync(0);
    }

    [Fact]
    public void Clears_History()
    {
        _viewModel.ClearCommand.Execute(null);

        _history.Received(1).ClearAsync();
    }

    [Fact]
    public void Filters_By_Search()
    {
        _viewModel.SearchText = "b";

        Assert.Equal(["b"], _viewModel.Items.Select(i => i.Id));
    }

    [Fact]
    public void Reloads_When_History_Changes()
    {
        _history.GetAsync().Returns(new HistoryState(true, 1000, [Saved("c")]));

        _history.Changed += Raise.Event<Action>();

        Assert.Equal(["c"], _viewModel.Items.Select(i => i.Id));
    }

    [Fact]
    public void First_Load_Is_Not_New()
    {
        Assert.DoesNotContain(_viewModel.Items, i => i.IsNew);
    }

    [Fact]
    public void Marks_New_Transcripts()
    {
        _history.GetAsync().Returns(new HistoryState(true, 1000, [Saved("c"), Saved("a")]));

        _history.Changed += Raise.Event<Action>();

        Assert.Equal([true, false], _viewModel.Items.Select(i => i.IsNew));
    }

    private static SavedTranscript Saved(string id) => new(
        id,
        new Transcript($"Text {id}", DateTimeOffset.Now, TimeSpan.FromSeconds(2), "tiny", "Tiny", TimeSpan.FromSeconds(0.3), UsedGpu: false));
}
