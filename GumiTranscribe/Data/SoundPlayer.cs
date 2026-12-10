using System.IO;
using System.Runtime.InteropServices;
using System.Security;

namespace GumiTranscribe.Data;

/// <summary>
/// Plays through Windows' own WAV player. The app's sounds are made in code, one soft note each: a higher one to
/// start and a lower one to stop. No audio files need shipping.
/// </summary>
public sealed class SoundPlayer : ISoundPlayer
{
    private const int SampleRate = 44100;

    /// <summary>Loudest point of the app's own sounds, before the volume setting turns them down.</summary>
    private const double Peak = 0.25;

    /// <summary>Longer files are surely not short sounds, and would be read on each hotkey press.</summary>
    private const int MaxFileBytes = 10_000_000;

    private static readonly Lazy<byte[]> _start = new(() => Chime(329.63));
    private static readonly Lazy<byte[]> _stop = new(() => Chime(261.63));

    private readonly object _lock = new();

    // Kept until the next sound: a player whose memory is collected mid-sound would cut it off.
    private System.Media.SoundPlayer? _playing;

    public void Play(Sound sound, string? file, double volume)
    {
        var player = new System.Media.SoundPlayer(new MemoryStream(file is null ? Builtin(sound) : Read(file)));

        lock (_lock)
        {
            _playing?.Stop();
            _playing?.Dispose();
            _playing = player;
            SetVolume(volume);

            try
            {
                player.Play();
            }
            catch (InvalidOperationException ex)
            {
                throw new SoundFileException(ex.Message, ex);
            }
        }
    }

    public void Check(string file) => Read(file);

    /// <summary>
    /// Sets the app's own volume in the Windows mixer, which every sound it plays goes through, the user's
    /// files included. Squared, because hearing is closer to that than to a straight line: half way sounds half as loud.
    /// </summary>
    private static void SetVolume(double volume)
    {
        var level = (uint)Math.Round(Math.Pow(Math.Clamp(volume, 0, 1), 2) * 0xFFFF);
        waveOutSetVolume(0, level | (level << 16));
    }

    /// <summary>A whole 16-bit mono WAV file of the app's own sound.</summary>
    public static byte[] Builtin(Sound sound) => sound == Sound.Start ? _start.Value : _stop.Value;

    /// <summary>True for a RIFF WAVE file with a format and a data chunk.</summary>
    public static bool IsWave(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..12].SequenceEqual("WAVE"u8))
        {
            return false;
        }

        var hasFormat = false;
        var position = 12;

        while (position + 8 <= bytes.Length)
        {
            var id = bytes.Slice(position, 4);
            var size = BitConverter.ToUInt32(bytes.Slice(position + 4, 4));

            if (id.SequenceEqual("fmt "u8))
            {
                hasFormat = true;
            }
            else if (id.SequenceEqual("data"u8))
            {
                return hasFormat;
            }

            // Chunks are padded to an even length.
            position += 8 + (int)Math.Min(size + (size & 1), int.MaxValue - 8 - position);
        }

        return false;
    }

    private static byte[] Read(string file)
    {
        byte[] bytes;

        try
        {
            if (new FileInfo(file).Length > MaxFileBytes)
            {
                throw new SoundFileException($"{file} is over {MaxFileBytes / 1_000_000} MB");
            }

            bytes = File.ReadAllBytes(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
                                       or ArgumentException or NotSupportedException)
        {
            throw new SoundFileException(ex.Message, ex);
        }

        return IsWave(bytes) ? bytes : throw new SoundFileException($"{file} is not a WAV file");
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutSetVolume(nint device, uint volume);

    /// <summary>One low note that swells in slowly, then fades into a soft, distant echo.</summary>
    private static byte[] Chime(double frequency)
    {
        const double lengthSeconds = 1.1;
        var mix = new double[(int)(SampleRate * lengthSeconds)];

        AddNote(mix, frequency);
        AddEcho(mix);

        return Wave(Normalize(mix));
    }

    /// <summary>
    /// A pure, round tone with no strike: it swells in over about a fifth of a second, then fades slowly. A second
    /// tone tuned a hair higher drifts against it for a faint, warm shimmer.
    /// </summary>
    private static void AddNote(double[] mix, double frequency)
    {
        const double attack = 0.18;
        const double ring = 0.3;
        for (var i = 0; i < mix.Length; i++)
        {
            var t = (double)i / SampleRate;
            var envelope = t < attack
                ? 0.5 - 0.5 * Math.Cos(Math.PI * t / attack)
                : Math.Exp(-(t - attack) / ring);
            var tone = Math.Sin(2 * Math.PI * frequency * t)
                       + 0.15 * Math.Sin(2 * Math.PI * (frequency + 0.6) * t);
            mix[i] += envelope * tone;
        }
    }

    /// <summary>Quiet, dull repeats further back, so the notes fade into a space rather than stop.</summary>
    private static void AddEcho(double[] mix)
    {
        var delay = (int)(SampleRate * 0.12);
        var dull = 0.0;

        for (var i = delay; i < mix.Length; i++)
        {
            dull += 0.12 * (mix[i - delay] - dull);
            mix[i] += 0.25 * dull;
        }
    }

    /// <summary>Scales to <see cref="Peak"/> at the loudest point and fades the end out to silence.</summary>
    private static short[] Normalize(double[] mix)
    {
        var peak = mix.Max(Math.Abs);
        var fade = SampleRate / 5;
        var samples = new short[mix.Length];

        for (var i = 0; i < mix.Length; i++)
        {
            var tail = Math.Min(1, (mix.Length - 1 - i) / (double)fade);
            samples[i] = (short)(mix[i] / peak * Peak * tail * short.MaxValue);
        }

        return samples;
    }

    private static byte[] Wave(short[] samples)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var dataBytes = samples.Length * 2;

        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);

        foreach (var sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();

        return stream.ToArray();
    }
}
