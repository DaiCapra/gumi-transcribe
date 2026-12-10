namespace GumikoTranscribe.Data;

/// <summary>Finds speech in audio as it is recorded.</summary>
public interface ISpeechDetector
{
    /// <summary>Starts a new stream, or returns null when the detector can't run, such as when its model is missing.</summary>
    ISpeechStream? Open();
}

/// <summary>
/// One clip's worth of speech detection. Audio goes in as 16 kHz mono samples, in pieces of any size, and each
/// call returns a speech probability, 0 to 1, for every frame it completed. Frames are counted from the
/// stream's first sample. Use from one thread at a time.
/// </summary>
public interface ISpeechStream : IDisposable
{
    /// <summary>Samples per frame: 512, or 32 ms, for Silero.</summary>
    int FrameSamples { get; }

    /// <summary>Adds audio and returns the probabilities of the frames it completed.</summary>
    float[] Feed(ReadOnlySpan<float> samples);

    /// <summary>Scores the incomplete last frame, padded with silence, and ends the stream.</summary>
    float[] Flush();
}
