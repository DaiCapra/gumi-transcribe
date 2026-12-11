using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Overlay;

namespace GumikoTranscribe.Tests.Presentation;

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
    public void Says_Model_Is_Loading()
    {
        _dictation.LoadingModelId.Returns("tiny");
        _dictation.LoadingChanged += Raise.Event<Action>();

        Assert.Equal(Strings.Overlay_LoadingModel, _viewModel.TranscribingText);
    }

    [Fact]
    public void Notes_Loading_While_Recording()
    {
        SetStatus(DictationStatus.Recording);
        _dictation.LoadingModelId.Returns("tiny");
        _dictation.LoadingChanged += Raise.Event<Action>();

        Assert.True(_viewModel.ShowsLoadingNote);
    }

    [Fact]
    public void Says_Transcribing_Once_Loaded()
    {
        _dictation.LoadingModelId.Returns("tiny");
        _dictation.LoadingChanged += Raise.Event<Action>();
        _dictation.LoadingModelId.Returns((string?)null);
        _dictation.LoadingChanged += Raise.Event<Action>();

        Assert.Equal(Strings.Status_Transcribing, _viewModel.TranscribingText);
    }

    [Fact]
    public void Hides_When_Done()
    {
        SetStatus(DictationStatus.Transcribing);
        SetStatus(DictationStatus.Idle);

        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public void Shows_Failure()
    {
        Fail("Transcription failed: boom");

        Assert.True(_viewModel.IsVisible);
        Assert.Equal("Transcription failed: boom", _viewModel.Error);
    }

    [Fact]
    public void Hides_After_Cancel()
    {
        SetState(new DictationState(DictationStatus.Idle, "Cancelled."));

        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public void Dismisses_Failure()
    {
        Fail("boom");

        _viewModel.Dismiss();

        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public void Close_Dismisses_Failure()
    {
        Fail("boom");

        _viewModel.CancelCommand.Execute(null);

        Assert.False(_viewModel.IsVisible);
        _dictation.DidNotReceive().Cancel();
    }

    [Fact]
    public void New_Clip_Clears_Failure()
    {
        Fail("boom");

        SetStatus(DictationStatus.Recording);

        Assert.False(_viewModel.IsFailed);
    }

    [Fact]
    public void Rises_With_Voice()
    {
        Speak(ticks: 20);

        Assert.True(Middle.Value > 0.6);
    }

    [Fact]
    public void Falls_Slowly()
    {
        Speak(ticks: 20);

        _viewModel.Tick();

        Assert.True(Middle.Value > 0.5);
    }

    [Fact]
    public void Tallest_In_Middle()
    {
        Speak(ticks: 20);

        Assert.True(Middle.Value > _viewModel.Bars[0].Value);
    }

    [Fact]
    public void Ripples_Outward()
    {
        SetStatus(DictationStatus.Recording);

        Speak(ticks: 1);

        Assert.True(Middle.Value > _viewModel.Bars[^1].Value);
    }

    [Fact]
    public void Still_While_Silent()
    {
        SetStatus(DictationStatus.Recording);

        _viewModel.Tick();
        _viewModel.Tick();

        Assert.All(_viewModel.Bars, bar => Assert.Equal(0, bar.Value));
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
    public void Shows_Text_So_Far()
    {
        SetStatus(DictationStatus.Recording);

        Hear("Hello there");

        Assert.Equal("Hello there", _viewModel.PartialFinished);
        Assert.True(_viewModel.HasPartial);
    }

    [Fact]
    public void Separates_Unfinished_Text()
    {
        SetStatus(DictationStatus.Recording);

        Hear("Hello there.", "How are");

        Assert.Equal("Hello there.", _viewModel.PartialFinished);
        Assert.Equal(" How are", _viewModel.PartialUnfinished);
    }

    [Fact]
    public void Clears_Text_When_Done()
    {
        SetStatus(DictationStatus.Recording);
        Hear("Hello there");

        SetStatus(DictationStatus.Idle);

        Assert.Null(_viewModel.Partial);
    }

    [Fact]
    public void Ignores_Text_When_Idle()
    {
        Hear("Hello there");

        Assert.Null(_viewModel.Partial);
    }

    [Fact]
    public void Keeps_End_Of_Long_Text()
    {
        var text = new PartialText(string.Join(" ", Enumerable.Range(1, 200)), "more");

        var tail = RecordingOverlayViewModel.Tail(text)!;

        Assert.StartsWith("…", tail.Finished);
        Assert.EndsWith(" 200", tail.Finished);
        Assert.Equal("more", tail.Unfinished);
        Assert.InRange(tail.Finished.Length + 1 + tail.Unfinished.Length, 1, RecordingOverlayViewModel.MaxPartialLength);
    }

    [Fact]
    public void Silence_Is_Empty()
    {
        Assert.Equal(0, RecordingOverlayViewModel.Scale(0.001f));
    }

    [Fact]
    public void Shows_Quiet_Microphone()
    {
        // A Bluetooth headset's speech, about -48 dB.
        Assert.True(RecordingOverlayViewModel.Scale(0.004f) > 0.2);
    }

    private LevelBar Middle => _viewModel.Bars[_viewModel.Bars.Count / 2];

    private void Speak(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            _dictation.LevelChanged += Raise.Event<Action<float>>(1f);
            _viewModel.Tick();
        }
    }

    private void Hear(string finished, string unfinished = "") =>
        _dictation.PartialTranscribed += Raise.Event<Action<PartialText>>(new PartialText(finished, unfinished));

    [Fact]
    public void Waits_For_Microphone()
    {
        SetStatus(DictationStatus.Recording);

        Assert.True(_viewModel.IsStartingMicrophone);
        Assert.False(_viewModel.ShowsBars);
    }

    [Fact]
    public void Shows_Bars_On_Sound()
    {
        SetStatus(DictationStatus.Recording);
        _viewModel.AddLevel(0.01f);

        Assert.False(_viewModel.IsStartingMicrophone);
        Assert.True(_viewModel.ShowsBars);
    }

    [Fact]
    public void Ignores_Silent_Packets()
    {
        SetStatus(DictationStatus.Recording);
        _viewModel.AddLevel(0);

        Assert.True(_viewModel.IsStartingMicrophone);
    }

    [Fact]
    public void Waits_Again_Next_Clip()
    {
        SetStatus(DictationStatus.Recording);
        _viewModel.AddLevel(0.01f);
        SetStatus(DictationStatus.Idle);
        SetStatus(DictationStatus.Recording);

        Assert.True(_viewModel.IsStartingMicrophone);
    }

    private void SetStatus(DictationStatus status) => SetState(new DictationState(status));

    private void Fail(string message) => SetState(new DictationState(DictationStatus.Idle, message, Failed: true));

    private void SetState(DictationState state) =>
        _dictation.StateChanged += Raise.Event<Action<DictationState>>(state);
}
