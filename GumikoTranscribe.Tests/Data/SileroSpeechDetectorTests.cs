using NSubstitute;
using GumikoTranscribe.Benchmark;
using GumikoTranscribe.Data;
using GumikoTranscribe.Tests.Controllers;

namespace GumikoTranscribe.Tests.Data;

public class SileroSpeechDetectorTests : IDisposable
{
    private readonly SileroSpeechDetector _detector = new(new FakeSettings(new AppSettings()).Store, Substitute.For<IAppLog>());

    static SileroSpeechDetectorTests()
    {
        // The backends are registered once per process; match TranscribeCppTranscriberTests.
        TranscribeCppTranscriber.Initialize(allowGpu: true);
    }

    [Fact]
    public void Scores_Every_Frame()
    {
        using var stream = _detector.Open()!;

        var probabilities = stream.Feed(new float[16000]);

        Assert.Equal(16000 / stream.FrameSamples, probabilities.Length);
    }

    [Fact]
    public void Silence_Is_Not_Speech()
    {
        using var stream = _detector.Open()!;

        var probabilities = stream.Feed(new float[16000]);

        Assert.All(probabilities, p => Assert.True(p < 0.5f));
    }

    [LocalModelFact]
    public void Hears_Speech()
    {
        using var stream = _detector.Open()!;

        var probabilities = stream.Feed(WaveFile.ReadSamples(LocalFiles.Clip));

        Assert.Contains(probabilities, p => p > 0.9f);
    }

    public void Dispose() => _detector.Dispose();
}
