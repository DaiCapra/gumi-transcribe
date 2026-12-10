using System.IO;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public sealed class SoundPlayerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("gumiko-sounds").FullName;
    private readonly SoundPlayer _player = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Builtin_Sounds_Are_Wave() =>
        Assert.True(SoundPlayer.IsWave(SoundPlayer.Builtin(Sound.Start)) && SoundPlayer.IsWave(SoundPlayer.Builtin(Sound.Stop)));

    [Fact]
    public void Accepts_Wave_File()
    {
        var file = Path.Combine(_folder, "start.wav");
        File.WriteAllBytes(file, SoundPlayer.Builtin(Sound.Start));

        _player.Check(file);
    }

    [Fact]
    public void Rejects_Other_File()
    {
        var file = Path.Combine(_folder, "notes.wav");
        File.WriteAllText(file, "not a sound");

        Assert.Throws<SoundFileException>(() => _player.Check(file));
    }

    [Fact]
    public void Rejects_Missing_File() =>
        Assert.Throws<SoundFileException>(() => _player.Check(Path.Combine(_folder, "gone.wav")));
}
