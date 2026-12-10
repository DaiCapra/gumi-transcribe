using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.History;

namespace GumiTranscribe.Tests.Presentation;

public class HistoryViewModelTests
{
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();
    private readonly IHistoryController _history = Substitute.For<IHistoryController>();
    private readonly HistoryViewModel _viewModel;

    public HistoryViewModelTests()
    {
        _dictation.State.Returns(new DictationState(DictationStatus.Idle));
        _history.GetAsync().Returns(new HistoryState(true, [Saved("a"), Saved("b")]));
        _viewModel = new HistoryViewModel(_dictation, _history);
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
    public void Clears_Only_After_Confirming()
    {
        _viewModel.ClearCommand.Execute(null);

        Assert.True(_viewModel.IsConfirmingClear);
        Assert.False(_viewModel.CanClear);
        _history.DidNotReceive().ClearAsync();

        _viewModel.ConfirmClearCommand.Execute(null);

        _history.Received(1).ClearAsync();
        Assert.False(_viewModel.IsConfirmingClear);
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
        _history.GetAsync().Returns(new HistoryState(true, [Saved("c")]));

        _history.Changed += Raise.Event<Action>();

        Assert.Equal(["c"], _viewModel.Items.Select(i => i.Id));
    }

    private static SavedTranscript Saved(string id) => new(
        id,
        new Transcript($"Text {id}", DateTimeOffset.Now, TimeSpan.FromSeconds(2), "tiny", "Tiny", TimeSpan.FromSeconds(0.3), UsedGpu: false));
}
