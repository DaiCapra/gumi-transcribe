using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Data;

public class AudioSamplesTests
{
    [Fact]
    public void Downmixes_To_Mono()
    {
        var bytes = Floats(0.2f, 0.4f, -0.2f, -0.6f);

        var mono = AudioSamples.ToMono(bytes, new SampleFormat(SampleEncoding.Float, 32, 2, 48000));

        Assert.Equal([0.3f, -0.4f], mono, Tolerance);
    }

    [Fact]
    public void Reads_Pcm16()
    {
        var bytes = Shorts(16384, -32768);

        var mono = AudioSamples.ToMono(bytes, new SampleFormat(SampleEncoding.Pcm, 16, 1, 48000));

        Assert.Equal([0.5f, -1f], mono, Tolerance);
    }

    [Fact]
    public void Reads_Pcm24()
    {
        byte[] bytes = [0x00, 0x00, 0x40, 0x00, 0x00, 0xC0];

        var mono = AudioSamples.ToMono(bytes, new SampleFormat(SampleEncoding.Pcm, 24, 1, 48000));

        Assert.Equal([0.5f, -0.5f], mono, Tolerance);
    }

    [Fact]
    public void Ignores_Partial_Frame()
    {
        var bytes = Floats(0.1f, 0.1f, 0.5f);

        var mono = AudioSamples.ToMono(bytes, new SampleFormat(SampleEncoding.Float, 32, 2, 48000));

        Assert.Single(mono);
    }

    [Fact]
    public void Resamples_To_16k()
    {
        var oneSecond = new float[48000];

        var resampled = AudioSamples.Resample(oneSecond, 48000);

        Assert.InRange(resampled.Length, 15900, 16100);
    }

    [Fact]
    public void Keeps_16k_Unchanged()
    {
        float[] samples = [0.1f, 0.2f];

        Assert.Equal(samples, AudioSamples.Resample(samples, 16000));
    }

    [Fact]
    public void Pads_Short_Clip()
    {
        var padded = AudioSamples.PadForWhisper([0.5f]);

        Assert.Equal(AudioSamples.MinWhisperSamples, padded.Length);
        Assert.Equal(0.5f, padded[0]);
        Assert.Equal(0f, padded[^1]);
    }

    [Fact]
    public void Keeps_Long_Clip()
    {
        var clip = new float[AudioSamples.MinWhisperSamples + 1];

        Assert.Same(clip, AudioSamples.PadForWhisper(clip));
    }

    [Fact]
    public void Measures_Rms()
    {
        Assert.Equal(0.5f, AudioSamples.Rms([0.5f, -0.5f]), 0.0001f);
    }

    [Fact]
    public void Silence_Has_Zero_Rms()
    {
        Assert.Equal(0f, AudioSamples.Rms([]));
    }

    [Fact]
    public void Trims_Quiet_Edges()
    {
        var clip = Clip(silent: 16000, loud: 16000);

        var trimmed = AudioSamples.TrimSilence(clip, padding: TimeSpan.Zero);

        Assert.Equal(16000, trimmed.Length);
    }

    [Fact]
    public void Keeps_Trim_Padding()
    {
        var clip = Clip(silent: 16000, loud: 16000);

        var trimmed = AudioSamples.TrimSilence(clip, padding: TimeSpan.FromMilliseconds(100));

        Assert.Equal(16000 + 2 * 1600, trimmed.Length);
    }

    [Fact]
    public void Keeps_Silent_Clip()
    {
        var clip = new float[16000];

        Assert.Same(clip, AudioSamples.TrimSilence(clip));
    }

    // Silence, then a loud stretch, then silence again.
    private static float[] Clip(int silent, int loud)
    {
        var clip = new float[2 * silent + loud];
        Array.Fill(clip, 0.5f, silent, loud);

        return clip;
    }

    private static readonly FloatTolerance Tolerance = new();

    private static byte[] Floats(params float[] values) =>
        values.SelectMany(BitConverter.GetBytes).ToArray();

    private static byte[] Shorts(params short[] values) =>
        values.SelectMany(BitConverter.GetBytes).ToArray();

    private sealed class FloatTolerance : IEqualityComparer<float>
    {
        public bool Equals(float x, float y) => Math.Abs(x - y) < 0.0001f;

        public int GetHashCode(float obj) => 0;
    }
}
