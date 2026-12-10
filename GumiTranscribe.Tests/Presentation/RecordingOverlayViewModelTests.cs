using NSubstitute;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.Overlay;

namespace GumiTranscribe.Tests.Presentation;

public class RecordingOverlayViewModelTests
{
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();
    private readonly RecordingOverlayViewModel _viewModel;

    public RecordingOverlayViewModelTests()
    {
        _dictation.State.Returns(new DictationState(DictationStatus.Idle));
        _viewModel = new RecordingOverlayViewModel(_dictation);
    }

    [Fact]
    public void Starts_Hidden()
    {
        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public void Shows_While_Recording()
    {
        SetStatus(DictationStatus.Recording);

        Assert.True(_viewModel.IsVisible);
    }

    [Fact]
    public void Shows_While_Transcribing()
    {
        SetStatus(DictationStatus.Recording);
        SetStatus(DictationStatus.Transcribing);

        Assert.True(_viewModel.IsVisible);
        Assert.True(_viewModel.IsTranscribing);
        Assert.False(_viewModel.IsRecording);
    }

    [Fact]
    public void Hides_When_Done()
    {
        SetStatus(DictationStatus.Transcribing);
        SetStatus(DictationStatus.Idle);

        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public void Draws_Loudest_Level()
    {
        _dictation.LevelChanged += Raise.Event<Action<float>>(0.1f);
        _dictation.LevelChanged += Raise.Event<Action<float>>(1f);

        _viewModel.Tick();

        Assert.Equal(1, _viewModel.Bars[^1].Value);
    }

    [Fact]
    public void Scrolls_Bars_Left()
    {
        _viewModel.AddLevel(1f);
        _viewModel.Tick();
        _viewModel.Tick();

        Assert.Equal(1, _viewModel.Bars[^2].Value);
        Assert.Equal(0, _viewModel.Bars[^1].Value);
    }

    [Fact]
    public void Clears_Bars_On_New_Clip()
    {
        _viewModel.AddLevel(1f);
        _viewModel.Tick();

        SetStatus(DictationStatus.Recording);

        Assert.All(_viewModel.Bars, bar => Assert.Equal(0, bar.Value));
    }

    [Fact]
    public void Close_Cancels_Clip()
    {
        _viewModel.CancelCommand.Execute(null);

        _dictation.Received(1).Cancel();
    }

    [Fact]
    public void Silence_Is_Empty()
    {
        Assert.Equal(0, RecordingOverlayViewModel.Scale(0.001f));
    }

    private void SetStatus(DictationStatus status) =>
        _dictation.StateChanged += Raise.Event<Action<DictationState>>(new DictationState(status));
}
