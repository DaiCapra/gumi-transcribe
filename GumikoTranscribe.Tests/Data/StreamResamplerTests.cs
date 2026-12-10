using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class StreamResamplerTests
{
    [Fact]
    public void Resamples_In_Pieces()
    {
        var resampler = new StreamResampler(48000);

        var total = Enumerable.Range(0, 100).Sum(_ => resampler.Process(new float[480]).Length);

        Assert.InRange(total, 15900, 16000);
    }

    [Fact]
    public void Keeps_16k_Unchanged()
    {
        var resampler = new StreamResampler(16000);

        Assert.Equal([0.1f, 0.2f], resampler.Process([0.1f, 0.2f]));
    }
}
