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
    public void Rises_With_Voice()
    {
        Speak(ticks: 20);

        Assert.True(_viewModel.Bars[3].Value > 0.9);
    }

    [Fact]
    public void Falls_Slowly()
    {
        Speak(ticks: 20);

        _viewModel.Tick();

        Assert.True(_viewModel.Bars[3].Value > 0.8);
    }

    [Fact]
    public void Tallest_In_Middle()
    {
        Speak(ticks: 20);

        Assert.True(_viewModel.Bars[3].Value > _viewModel.Bars[0].Value);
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

    private void Speak(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            _dictation.LevelChanged += Raise.Event<Action<float>>(1f);
            _viewModel.Tick();
        }
    }

    private void SetStatus(DictationStatus status) =>
        _dictation.StateChanged += Raise.Event<Action<DictationState>>(new DictationState(status));
}
