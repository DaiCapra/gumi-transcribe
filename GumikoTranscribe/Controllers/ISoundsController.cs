namespace GumikoTranscribe.Controllers;

public enum SoundCue
{
    /// <summary>Recording started.</summary>
    Start,

    /// <summary>Recording stopped.</summary>
    Stop,
}

/// <param name="Enabled">Whether a sound plays when recording starts and stops.</param>
/// <param name="StartFile">The WAV file played at the start, or null for the app's own sound.</param>
/// <param name="StopFile">The WAV file played at the stop, or null for the app's own sound.</param>
/// <param name="Volume">How loud the sounds play, from 0 to 100.</param>
public sealed record SoundsState(bool Enabled, string? StartFile, string? StopFile, int Volume = 50);

/// <summary>
/// The sounds played when recording starts and stops. Every method does its disk work off the caller's thread,
/// so the UI can call them directly.
/// </summary>
public interface ISoundsController
{
    /// <summary>Raised when the sound settings change, such as after resetting all settings. Any thread.</summary>
    event EventHandler? Changed;

    /// <summary>Starts playing the sounds as recordings start and stop. Call once.</summary>
    void Start();

    Task<SoundsState> GetAsync();

    Task SetEnabledAsync(bool enabled);

    /// <summary>Saves how loud the sounds play, from 0 to 100.</summary>
    Task SetVolumeAsync(int volume);

    /// <summary>
    /// Saves a WAV file to play, or null for the app's own sound. Returns false and changes nothing when the
    /// file can't be played.
    /// </summary>
    Task<bool> SetFileAsync(SoundCue cue, string? file);

    /// <summary>Plays a sound as it is set now, to try it.</summary>
    Task PlayAsync(SoundCue cue);
}
