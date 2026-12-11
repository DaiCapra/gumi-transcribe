namespace GumikoTranscribe.Data;

/// <summary>The microphone is missing, unplugged, in use elsewhere, or records in a format we can't read.</summary>
public sealed class AudioDeviceException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Records one clip at a time from a microphone.</summary>
public interface IAudioRecorder
{
    /// <summary>
    /// Loudness of each captured buffer, 0 to 1, about every 10 ms while recording.
    /// Raised on the capture thread, so listeners must not touch the UI directly.
    /// </summary>
    event Action<float>? Level;

    /// <summary>
    /// New audio, as 16 kHz mono samples, about every 10 ms while recording. Together they make up the clip
    /// <see cref="Stop"/> returns. Raised on the capture thread.
    /// </summary>
    event Action<float[]>? Samples;

    bool IsRecording { get; }

    /// <summary>
    /// How long the microphone stays open after <see cref="Stop"/>, so a clip started meanwhile on the same
    /// microphone starts at once. Zero closes it right away. Bluetooth headsets take a second or more to open.
    /// </summary>
    TimeSpan KeepOpen { get; set; }

    /// <summary>Starts recording. A null id means the Windows default microphone.</summary>
    /// <exception cref="AudioDeviceException">The device can't be opened.</exception>
    /// <exception cref="InvalidOperationException">Already recording.</exception>
    void Start(string? deviceId);

    /// <summary>Stops recording and returns the clip as 16 kHz mono samples.</summary>
    /// <exception cref="AudioDeviceException">The device failed while recording.</exception>
    /// <exception cref="InvalidOperationException">Not recording.</exception>
    float[] Stop();
}
