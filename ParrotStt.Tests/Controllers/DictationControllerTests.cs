using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ParrotStt.Controllers;
using ParrotStt.Data;

namespace ParrotStt.Tests.Controllers;

public class DictationControllerTests
{
    private const int OneSecond = AudioSamples.WhisperSampleRate;

    private static readonly ModelInfo _tiny = new("tiny", "Tiny", "", "ggml-tiny.bin", new Uri("https://x/"), 1, "");

    private readonly IKeyboardHook _hook = Substitute.For<IKeyboardHook>();
    private readonly IAudioRecorder _recorder = Substitute.For<IAudioRecorder>();
    private readonly ITranscriber _transcriber = Substitute.For<ITranscriber>();
    private readonly IModelStore _store = Substitute.For<IModelStore>();
    private readonly IAppLog _log = Substitute.For<IAppLog>();
    private readonly DictationController _controller;
    private readonly List<Transcript> _transcripts = [];
    private AppSettings _saved = new() { ActiveModelId = "tiny", MicrophoneId = "mic-1" };

    public DictationControllerTests()
    {
        var settings = Substitute.For<ISettingsStore>();
        settings.Load().Returns(_ => _saved);
        var catalog = Substitute.For<IModelCatalog>();
        catalog.Models.Returns([_tiny]);
        _store.IsDownloaded(_tiny).Returns(true);
        _store.GetPath(_tiny).Returns("C:\\models\\ggml-tiny.bin");
        _recorder.Stop().Returns(new float[OneSecond]);
        _transcriber.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("hello world");

        _controller = new DictationController(
            _hook, _recorder, _transcriber, settings, catalog, _store,
            Substitute.For<IModelsController>(), _log);
        _controller.Transcribed += _transcripts.Add;
    }

    [Fact]
    public async Task Records_On_Press()
    {
        await _controller.PressAsync();

        Assert.Equal(DictationStatus.Recording, _controller.State.Status);
    }

    [Fact]
    public async Task Uses_Saved_Microphone()
    {
        await _controller.PressAsync();

        _recorder.Received(1).Start("mic-1");
    }

    [Fact]
    public async Task Transcribes_On_Release()
    {
        await RecordAsync();

        Assert.Equal("hello world", Assert.Single(_transcripts).Text);
        Assert.Equal(DictationStatus.Idle, _controller.State.Status);
    }

    [Fact]
    public async Task Loads_Active_Model()
    {
        await RecordAsync();

        await _transcriber.Received().LoadAsync("C:\\models\\ggml-tiny.bin", Accelerator.Cpu, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Errors_Without_Model()
    {
        _saved = _saved with { ActiveModelId = null };

        await _controller.PressAsync();

        Assert.Equal(DictationStatus.Idle, _controller.State.Status);
        Assert.Contains("Download a model", _controller.State.Message);
        _recorder.DidNotReceive().Start(Arg.Any<string?>());
    }

    [Fact]
    public async Task Skips_Short_Clip()
    {
        _recorder.Stop().Returns(new float[OneSecond / 10]);

        await RecordAsync();

        Assert.Empty(_transcripts);
        Assert.Contains("Too short", _controller.State.Message);
    }

    [Fact]
    public async Task Skips_Silent_Clip()
    {
        await RecordAsync(level: 0);

        Assert.Empty(_transcripts);
        Assert.Contains("Nothing was heard", _controller.State.Message);
    }

    [Fact]
    public async Task Skips_Empty_Text()
    {
        _transcriber.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("");

        await RecordAsync();

        Assert.Empty(_transcripts);
        Assert.Contains("No words", _controller.State.Message);
    }

    [Fact]
    public async Task Ignores_Press_While_Busy()
    {
        await _controller.PressAsync();
        await _controller.PressAsync();

        _recorder.Received(1).Start(Arg.Any<string?>());
    }

    [Fact]
    public async Task Ignores_Release_When_Idle()
    {
        await _controller.ReleaseAsync();

        _recorder.DidNotReceive().Stop();
    }

    [Fact]
    public async Task Reports_Missing_Device()
    {
        _recorder.When(r => r.Start(Arg.Any<string?>())).Throw(new AudioDeviceException("The selected microphone is not connected."));

        await _controller.PressAsync();

        Assert.Equal(DictationStatus.Idle, _controller.State.Status);
        Assert.Equal("The selected microphone is not connected.", _controller.State.Message);
    }

    [Fact]
    public async Task Reports_Failed_Transcription()
    {
        _transcriber.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("boom"));

        await RecordAsync();

        Assert.Equal(DictationStatus.Idle, _controller.State.Status);
        Assert.Contains("boom", _controller.State.Message);
    }

    [Fact]
    public async Task Never_Logs_Text()
    {
        await RecordAsync();

        _log.DidNotReceive().Write(Arg.Is<string>(message => message.Contains("hello")));
    }

    [Fact]
    public async Task Stops_Off_Caller_Thread()
    {
        var callerThread = Environment.CurrentManagedThreadId;
        var stopThread = 0;
        _recorder.Stop().Returns(_ =>
        {
            stopThread = Environment.CurrentManagedThreadId;
            return new float[OneSecond];
        });

        await RecordAsync();

        Assert.NotEqual(callerThread, stopThread);
    }

    [Fact]
    public void Hotkey_Starts_Recording()
    {
        _controller.Start();

        _hook.Pressed += Raise.Event<Action>();

        Assert.Equal(DictationStatus.Recording, _controller.State.Status);
    }

    private async Task RecordAsync(float level = 0.1f)
    {
        await _controller.PressAsync();
        _recorder.Level += Raise.Event<Action<float>>(level);
        await _controller.ReleaseAsync();
    }
}
