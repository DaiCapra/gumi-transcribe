namespace GumikoTranscribe.Data;

public enum Sound
{
    /// <summary>Recording started.</summary>
    Start,

    /// <summary>Recording stopped.</summary>
    Stop,
}

/// <summary>A sound file that can't be played, with the reason.</summary>
public sealed class SoundFileException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Plays short sounds on the default speakers. Sounds may overlap: an older one fades out as a new one starts.</summary>
public interface ISoundPlayer
{
    /// <summary>
    /// Starts playing a WAV file, or the app's own sound when <paramref name="file"/> is null, and returns at once.
    /// A sound still playing is cut off. <paramref name="volume"/> goes from 0 (silent) to 1 (as loud as the file).
    /// </summary>
    /// <exception cref="SoundFileException">The file is missing or not a WAV file that Windows can play.</exception>
    /// <exception cref="AudioDeviceException">The speakers can't be opened, such as when none are connected.</exception>
    void Play(Sound sound, string? file, double volume);

    /// <summary>Checks that a file can be played, without playing it.</summary>
    /// <exception cref="SoundFileException">The file is missing or not a WAV file that Windows can play.</exception>
    void Check(string file);
}
