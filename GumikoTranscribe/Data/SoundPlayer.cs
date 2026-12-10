using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace GumikoTranscribe.Data;

/// <summary>
/// Plays through Windows' own WAV player. The app's own sounds are a soft, low bong, a little lower to stop, made
/// from Kenney's bong_001 (CC0) and embedded in the app.
/// </summary>
public sealed class SoundPlayer : ISoundPlayer, IDisposable
{
    /// <summary>Longer files are surely not short sounds, and would be read on each hotkey press.</summary>
    private const int MaxFileBytes = 10_000_000;

    private static readonly Lazy<byte[]> _start = new(() => Embedded("sounds/start.wav"));
    private static readonly Lazy<byte[]> _stop = new(() => Embedded("sounds/stop.wav"));

    /// <summary>How long an older sound takes to fade out when a new one starts. Cutting it off would click.</summary>
    private const double FadeOutSeconds = 0.03;

    /// <summary>How long the output stays open after the last sound, so quick presses don't reopen it each time.</summary>
    private static readonly TimeSpan _idleClose = TimeSpan.FromSeconds(3);

    private readonly object _lock = new();
    private readonly List<Voice> _voices = [];
    private readonly Timer _idleTimer;
    private WasapiOut? _output;
    private MixingSampleProvider? _mixer;
    private DateTime _lastEnd;

    public SoundPlayer()
    {
        _idleTimer = new Timer(_ => CloseWhenIdle());

        // Earlier versions set the volume through the app's own level in the Windows mixer, and Windows keeps it.
        // The volume is now applied to the sound itself, so that level goes back to full.
        waveOutSetVolume(0, 0xFFFFFFFF);
    }

    public void Play(Sound sound, string? file, double volume)
    {
        var clip = Decode(file is null ? Builtin(sound) : Read(file));

        // Squared, because hearing is closer to that than to a straight line: half way sounds about half as loud.
        var gain = (float)Math.Pow(Math.Clamp(volume, 0, 1), 2);

        lock (_lock)
        {
            var mixer = Open();
            var format = mixer.WaveFormat;
            var voice = new Voice(Resample(clip, format.SampleRate), gain, format.SampleRate, format.Channels, (int)(format.SampleRate * FadeOutSeconds));

            foreach (var playing in _voices)
            {
                playing.FadeOut();
            }

            _voices.RemoveAll(playing => playing.Finished);
            _voices.Add(voice);
            mixer.AddMixerInput(voice);

            var end = DateTime.UtcNow + TimeSpan.FromSeconds((double)voice.Length / format.SampleRate);
            _lastEnd = end > _lastEnd ? end : _lastEnd;
            _idleTimer.Change(_lastEnd - DateTime.UtcNow + _idleClose, Timeout.InfiniteTimeSpan);
        }
    }

    public void Check(string file) => Decode(Read(file));

    public void Dispose()
    {
        _idleTimer.Dispose();

        lock (_lock)
        {
            Close();
        }
    }

    /// <summary>
    /// The default speakers, opened in Windows' own format and fed silence between sounds. Opened once per burst
    /// of sounds and closed after, so the app holds no audio stream while it is idle.
    /// </summary>
    private MixingSampleProvider Open()
    {
        if (_mixer is not null)
        {
            return _mixer;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
            var mixFormat = device.AudioClient.MixFormat;
            var mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(mixFormat.SampleRate, mixFormat.Channels))
            {
                ReadFully = true,
            };
            var output = new WasapiOut(device, AudioClientShareMode.Shared, true, 50);

            output.Init(mixer);
            output.Play();
            _output = output;
            _mixer = mixer;

            return mixer;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
        {
            Close();

            throw new AudioDeviceException($"Could not open the speakers: {ex.Message}", ex);
        }
    }

    private void CloseWhenIdle()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow >= _lastEnd)
            {
                Close();
            }
        }
    }

    private void Close()
    {
        _output?.Stop();
        _output?.Dispose();
        _output = null;
        _mixer = null;
        _voices.Clear();
    }

    /// <summary>A WAV file as mono samples, with its sample rate.</summary>
    private static (float[] Samples, int SampleRate) Decode(byte[] bytes)
    {
        try
        {
            using var reader = new WaveFileReader(new MemoryStream(bytes));
            var provider = reader.ToSampleProvider();
            var channels = provider.WaveFormat.Channels;
            var all = new List<float>();
            var buffer = new float[provider.WaveFormat.SampleRate * channels];
            int read;

            while ((read = provider.Read(buffer)) > 0)
            {
                for (var i = 0; i + channels <= read; i += channels)
                {
                    var sum = 0f;

                    for (var c = 0; c < channels; c++)
                    {
                        sum += buffer[i + c];
                    }

                    all.Add(sum / channels);
                }
            }

            return (all.ToArray(), provider.WaveFormat.SampleRate);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException
                                       or NotSupportedException or EndOfStreamException)
        {
            throw new SoundFileException(ex.Message, ex);
        }
    }

    private static float[] Resample((float[] Samples, int SampleRate) clip, int sampleRate)
    {
        if (clip.SampleRate == sampleRate)
        {
            return clip.Samples;
        }

        var source = new ArraySampleProvider(clip.Samples, clip.SampleRate);
        var resampler = new WdlResamplingSampleProvider(source, sampleRate);
        var all = new List<float>();
        var buffer = new float[sampleRate];
        int read;

        while ((read = resampler.Read(buffer)) > 0)
        {
            all.AddRange(buffer.AsSpan(0, read));
        }

        return all.ToArray();
    }

    /// <summary>The app's own sound, a whole WAV file.</summary>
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

    private static byte[] Embedded(string name)
    {
        using var stream = typeof(SoundPlayer).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The embedded {name} is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);

        return copy.ToArray();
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

    /// <summary>Mono samples read once from start to end.</summary>
    private sealed class ArraySampleProvider(float[] samples, int sampleRate) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);

        public int Read(Span<float> buffer)
        {
            var read = Math.Min(buffer.Length, samples.Length - _position);
            samples.AsSpan(_position, read).CopyTo(buffer);
            _position += read;

            return read;
        }
    }

    /// <summary>
    /// One sound playing in the mix, at its own volume, on every speaker channel. It ends at its last sample, or
    /// sooner after <see cref="FadeOut"/>. The mixer drops it once it ends.
    /// </summary>
    private sealed class Voice(float[] samples, float gain, int sampleRate, int channels, int fadeLength) : ISampleProvider
    {
        private int _position;

        // Samples left in the fade, or -1 while not fading. Set from the thread that plays the next sound.
        private volatile int _fadeLeft = -1;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);

        public int Length => samples.Length;

        public bool Finished { get; private set; }

        public void FadeOut()
        {
            if (_fadeLeft < 0)
            {
                _fadeLeft = fadeLength;
            }
        }

        public int Read(Span<float> buffer)
        {
            var frames = buffer.Length / channels;
            var written = 0;

            for (; written < frames && _position < samples.Length && _fadeLeft != 0; written++)
            {
                var value = samples[_position++] * gain;
                var fadeLeft = _fadeLeft;

                if (fadeLeft > 0)
                {
                    value *= (float)fadeLeft / fadeLength;
                    _fadeLeft = fadeLeft - 1;
                }

                for (var c = 0; c < channels; c++)
                {
                    buffer[written * channels + c] = value;
                }
            }

            Finished = written < frames;

            return written * channels;
        }
    }
}
