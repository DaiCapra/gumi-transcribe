using NAudio.Dsp;

namespace GumiTranscribe.Data;

/// <summary>
/// Converts mono audio to 16 kHz piece by piece as it arrives, keeping the filter state between pieces, so the
/// output is one continuous signal. Uses the same filter as <see cref="AudioSamples.Resample"/>.
/// </summary>
public sealed class StreamResampler
{
    private readonly WdlResampler? _resampler;
    private readonly double _ratio;

    public StreamResampler(int fromRate, int toRate = AudioSamples.WhisperSampleRate)
    {
        _ratio = (double)toRate / fromRate;

        if (fromRate == toRate)
        {
            return;
        }

        _resampler = new WdlResampler();
        _resampler.SetMode(true, 2, false);
        _resampler.SetFilterParms();
        _resampler.SetFeedMode(true);
        _resampler.SetRates(fromRate, toRate);
    }

    /// <summary>Returns the output for <paramref name="input"/>. The filter holds back a few samples, which come out with the next piece.</summary>
    public float[] Process(ReadOnlySpan<float> input)
    {
        if (_resampler is null || input.IsEmpty)
        {
            return input.ToArray();
        }

        var wanted = _resampler.ResamplePrepare(input.Length, 1, out var buffer);
        input[..wanted].CopyTo(buffer);

        var output = new float[(int)(wanted * _ratio) + 64];
        var written = _resampler.ResampleOut(output, wanted, output.Length, 1);

        return written == output.Length ? output : output[..written];
    }
}
