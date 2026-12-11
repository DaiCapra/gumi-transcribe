using GumikoTranscribe.Benchmark;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class TranscribeCppTranscriberTests
{
    // The backends are registered once per process; allow the GPU so the GPU test can run in any order.
    static TranscribeCppTranscriberTests()
    {
        TranscribeCppTranscriber.Initialize(allowGpu: true);
    }

    [Fact]
    public async Task Rejects_Without_Model()
    {
        using var transcriber = new TranscribeCppTranscriber();

        await Assert.ThrowsAsync<InvalidOperationException>(() => transcriber.TranscribeAsync(new float[16000]));
    }

    [Fact]
    public async Task Rejects_Missing_File()
    {
        using var transcriber = new TranscribeCppTranscriber();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => transcriber.LoadAsync(Path.Combine(Path.GetTempPath(), "missing-model.bin"), Accelerator.Cpu));
    }

    [LocalModelFact]
    public async Task Transcribes_Clip()
    {
        using var transcriber = new TranscribeCppTranscriber();
        await transcriber.LoadAsync(LocalFiles.TinyModel, Accelerator.Cpu);

        var text = await transcriber.TranscribeAsync(WaveFile.ReadSamples(LocalFiles.Clip));

        Assert.Contains("slow communication channels", text);
    }

    [LocalModelFact]
    public async Task Uses_Vocabulary()
    {
        using var transcriber = new TranscribeCppTranscriber();
        await transcriber.LoadAsync(LocalFiles.TinyModel, Accelerator.Cpu);

        var text = await transcriber.TranscribeAsync(WaveFile.ReadSamples(LocalFiles.Clip), vocabulary: ["Slow-Comms"]);

        // Without the word list Tiny writes "slow communication channels".
        Assert.Contains("slow-communication channels", text);
    }

    [LocalModelFact]
    public async Task Runs_On_Cpu()
    {
        using var transcriber = new TranscribeCppTranscriber();

        await transcriber.LoadAsync(LocalFiles.TinyModel, Accelerator.Cpu);

        Assert.False(transcriber.UsesGpu);
        Assert.Equal("CPU", transcriber.Device);
    }

    [GpuFact]
    public async Task Uses_Gpu()
    {
        using var transcriber = new TranscribeCppTranscriber();

        await transcriber.LoadAsync(LocalFiles.TinyModel, Accelerator.Gpu);

        Assert.True(transcriber.UsesGpu);
        Assert.NotEqual("CPU", transcriber.Device);
    }

    [LocalModelFact]
    public async Task Unloads_Model()
    {
        using var transcriber = new TranscribeCppTranscriber();
        await transcriber.LoadAsync(LocalFiles.TinyModel, Accelerator.Cpu);

        await transcriber.UnloadAsync();

        Assert.Null(transcriber.LoadedModelPath);
        Assert.Null(transcriber.Device);
    }
}
