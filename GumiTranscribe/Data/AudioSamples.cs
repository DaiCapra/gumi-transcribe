using System.Buffers.Binary;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace GumiTranscribe.Data;

public enum SampleEncoding
{
    Pcm,
    Float,
}

/// <summary>The layout of raw captured audio: how each sample is stored, and how many channels are interleaved.</summary>
public sealed record SampleFormat(SampleEncoding Encoding, int BitsPerSample, int Channels, int SampleRate)
{
    public int BlockAlign => BitsPerSample / 8 * Channels;
}

/// <summary>Turns captured audio into what Whisper wants: mono float samples at 16 kHz.</summary>
public static class AudioSamples
{
    public const int WhisperSampleRate = 16000;

    /// <summary>Decodes interleaved raw samples and averages the channels into one. A trailing partial frame is ignored.</summary>
    public static float[] ToMono(ReadOnlySpan<byte> bytes, SampleFormat format)
    {
        var bytesPerSample = format.BitsPerSample / 8;
        var frames = bytes.Length / format.BlockAlign;
        var mono = new float[frames];

        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;

            for (var channel = 0; channel < format.Channels; channel++)
            {
                var offset = frame * format.BlockAlign + channel * bytesPerSample;
                sum += ReadSample(bytes.Slice(offset, bytesPerSample), format);
            }

            mono[frame] = sum / format.Channels;
        }

        return mono;
    }

    /// <summary>Converts mono samples from one sample rate to another, with filtering so high pitches don't alias.</summary>
    public static float[] Resample(float[] samples, int fromRate, int toRate = WhisperSampleRate)
    {
        if (fromRate == toRate || samples.Length == 0)
        {
            return (float[])samples.Clone();
        }

        var resampler = new WdlResamplingSampleProvider(new ArraySampleProvider(samples, fromRate), toRate);
        var result = new List<float>((int)((long)samples.Length * toRate / fromRate) + 1024);
        var buffer = new float[4096];
        int read;

        while ((read = resampler.Read(buffer)) > 0)
        {
            result.AddRange(buffer.AsSpan(0, read));
        }

        return result.ToArray();
    }

    /// <summary>
    /// whisper.cpp skips clips under one second, so shorter ones get trailing silence.
    /// A little more than one second, so rounding inside whisper.cpp can't put it under.
    /// </summary>
    public const int MinWhisperSamples = WhisperSampleRate * 11 / 10;

    /// <summary>Returns the clip padded with silence to <see cref="MinWhisperSamples"/>, or unchanged when long enough.</summary>
    public static float[] PadForWhisper(float[] samples)
    {
        if (samples.Length >= MinWhisperSamples)
        {
            return samples;
        }

        var padded = new float[MinWhisperSamples];
        samples.CopyTo(padded, 0);

        return padded;
    }

    /// <summary>Length of the windows <see cref="TrimSilence"/> measures: 20 ms at 16 kHz.</summary>
    private const int TrimWindow = WhisperSampleRate / 50;

    /// <summary>
    /// Cuts the quiet stretches at the start and end of a 16 kHz clip, such as the pause before speaking and
    /// after the last word, so the model has less audio to work through. A window counts as quiet when it is
    /// under <paramref name="relativeLevel"/> of the loudest one; <paramref name="padding"/> of the quiet part
    /// is kept on each side so soft first and last sounds aren't clipped. Returns the clip unchanged when
    /// there is nothing to cut.
    /// </summary>
    public static float[] TrimSilence(float[] samples, float relativeLevel = 0.05f, TimeSpan? padding = null)
    {
        var windows = samples.Length / TrimWindow;

        if (windows == 0)
        {
            return samples;
        }

        var levels = new float[windows];

        for (var i = 0; i < windows; i++)
        {
            levels[i] = Rms(samples.AsSpan(i * TrimWindow, TrimWindow));
        }

        var threshold = levels.Max() * relativeLevel;
        var first = Array.FindIndex(levels, level => level > threshold);
        var last = Array.FindLastIndex(levels, level => level > threshold);

        if (first < 0)
        {
            return samples;
        }

        var pad = (int)((padding ?? TimeSpan.FromMilliseconds(300)).TotalSeconds * WhisperSampleRate);
        var start = Math.Max(0, first * TrimWindow - pad);
        var end = Math.Min(samples.Length, (last + 1) * TrimWindow + pad);

        return start == 0 && end == samples.Length ? samples : samples[start..end];
    }

    /// <summary>Root mean square loudness, from 0 for silence to 1 for a full-scale square wave.</summary>
    public static float Rms(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty)
        {
            return 0;
        }

        double sum = 0;

        foreach (var sample in samples)
        {
            sum += sample * sample;
        }

        return (float)Math.Sqrt(sum / samples.Length);
    }

    private static float ReadSample(ReadOnlySpan<byte> bytes, SampleFormat format) =>
        (format.Encoding, format.BitsPerSample) switch
        {
            (SampleEncoding.Float, 32) => BinaryPrimitives.ReadSingleLittleEndian(bytes),
            (SampleEncoding.Pcm, 16) => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f,
            (SampleEncoding.Pcm, 24) => (bytes[0] | bytes[1] << 8 | (sbyte)bytes[2] << 16) / 8388608f,
            (SampleEncoding.Pcm, 32) => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648f,
            _ => throw new NotSupportedException($"{format.BitsPerSample}-bit {format.Encoding} audio is not supported."),
        };

    private sealed class ArraySampleProvider(float[] samples, int sampleRate) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);

        public int Read(Span<float> buffer)
        {
            var count = Math.Min(buffer.Length, samples.Length - _position);
            samples.AsSpan(_position, count).CopyTo(buffer);
            _position += count;

            return count;
        }
    }
}
