using NSubstitute;
using NSubstitute.ExceptionExtensions;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class SoundsControllerTests
{
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();
    private readonly ISoundPlayer _player = Substitute.For<ISoundPlayer>();
    private readonly FakeSettings _settings = new(new AppSettings { PlaySounds = true });
    private readonly SoundsController _controller;

    public SoundsControllerTests()
    {
        _controller = new SoundsController(_dictation, _settings.Store, _player, Substitute.For<IAppLog>());
        _controller.Start();
    }

    [Fact]
    public async Task Plays_Start_Sound()
    {
        await ChangeStateAsync(DictationStatus.Recording);

        _player.Received(1).Play(Sound.Start, null, Arg.Any<double>());
    }

    [Fact]
    public async Task Plays_Stop_Sound()
    {
        await ChangeStateAsync(DictationStatus.Recording, DictationStatus.Transcribing);

        _player.Received(1).Play(Sound.Stop, null, Arg.Any<double>());
    }

    [Fact]
    public async Task Plays_Stop_On_Cancel()
    {
        await ChangeStateAsync(DictationStatus.Recording, DictationStatus.Idle);

        _player.Received(1).Play(Sound.Stop, null, Arg.Any<double>());
    }

    [Fact]
    public async Task Silent_When_Off()
    {
        _settings.Saved = new AppSettings { PlaySounds = false };

        await ChangeStateAsync(DictationStatus.Recording);

        _player.DidNotReceiveWithAnyArgs().Play(default, default, default);
    }

    [Fact]
    public void Off_By_Default() => Assert.False(new AppSettings().PlaySounds);

    [Fact]
    public async Task Plays_Chosen_File()
    {
        _settings.Saved = new AppSettings { PlaySounds = true, StartSoundFile = "C:\\beep.wav" };

        await ChangeStateAsync(DictationStatus.Recording);

        _player.Received(1).Play(Sound.Start, "C:\\beep.wav", Arg.Any<double>());
    }

    [Fact]
    public async Task Falls_Back_To_Default()
    {
        _settings.Saved = new AppSettings { PlaySounds = true, StartSoundFile = "C:\\gone.wav" };
        _player.When(player => player.Play(Sound.Start, "C:\\gone.wav", Arg.Any<double>())).Throw(new SoundFileException("missing"));

        await ChangeStateAsync(DictationStatus.Recording);

        _player.Received(1).Play(Sound.Start, null, Arg.Any<double>());
    }

    [Fact]
    public async Task Survives_Missing_Speakers()
    {
        _player.When(player => player.Play(Arg.Any<Sound>(), Arg.Any<string?>(), Arg.Any<double>()))
            .Throw(new AudioDeviceException("no speakers"));

        await ChangeStateAsync(DictationStatus.Recording);

        Assert.True(_controller.Played.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Plays_At_Saved_Volume()
    {
        _settings.Saved = new AppSettings { PlaySounds = true, SoundVolume = 30 };

        await ChangeStateAsync(DictationStatus.Recording);

        _player.Received(1).Play(Sound.Start, null, 0.3);
    }

    [Fact]
    public async Task Saves_Volume()
    {
        await _controller.SetVolumeAsync(70);

        Assert.Equal(70, _settings.Saved.SoundVolume);
    }

    [Fact]
    public async Task Saves_Chosen_File()
    {
        Assert.True(await _controller.SetFileAsync(SoundCue.Stop, "C:\\ding.wav"));

        Assert.Equal("C:\\ding.wav", _settings.Saved.StopSoundFile);
    }

    [Fact]
    public async Task Rejects_Bad_File()
    {
        _player.When(player => player.Check("C:\\notes.txt")).Throw(new SoundFileException("not a WAV file"));

        Assert.False(await _controller.SetFileAsync(SoundCue.Start, "C:\\notes.txt"));
        Assert.Null(_settings.Saved.StartSoundFile);
    }

    private async Task ChangeStateAsync(params DictationStatus[] statuses)
    {
        foreach (var status in statuses)
        {
            _dictation.StateChanged += Raise.Event<Action<DictationState>>(new DictationState(status));
        }

        await _controller.Played;
    }
}
