using GumiTranscribe.Data;

namespace GumiTranscribe.Tests.Data;

public class TranscriberTests
{
    [Theory]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData(" (music) ")]
    public void Drops_Marker(string segment)
    {
        Assert.True(Transcriber.IsNonSpeechMarker(segment));
    }

    [Theory]
    [InlineData(" Hello there.")]
    [InlineData("(a) first and (b) second")]
    [InlineData("[")]
    public void Keeps_Speech(string segment)
    {
        Assert.False(Transcriber.IsNonSpeechMarker(segment));
    }

    [Fact]
    public void Reads_Vulkan_Device()
    {
        var device = Transcriber.ParseVulkanDevice(
            "ggml_vulkan: 0 = NVIDIA GeForce GTX 1650 (NVIDIA) | uma: 0 | fp16: 1 | bf16: 0");

        Assert.Equal((0, "NVIDIA GeForce GTX 1650"), device);
    }

    [Fact]
    public void Reads_Gpu_Backend()
    {
        Assert.Equal("Vulkan0", Transcriber.ParseBackend("whisper_model_load:      Vulkan0 total size =    77.11 MB"));
    }

    [Fact]
    public void Reads_Cpu_Backend()
    {
        Assert.Equal("", Transcriber.ParseBackend("whisper_model_load:        CPU total size =    77.11 MB"));
    }

    [Fact]
    public void Ignores_Other_Lines()
    {
        Assert.Null(Transcriber.ParseBackend("whisper_backend_init_gpu: using Vulkan0 backend"));
        Assert.Null(Transcriber.ParseVulkanDevice("whisper_model_load: Vulkan0 total size = 573.40 MB"));
    }

    [Fact]
    public async Task Rejects_Without_Model()
    {
        using var transcriber = new Transcriber();

        await Assert.ThrowsAsync<InvalidOperationException>(() => transcriber.TranscribeAsync(new float[16000]));
    }
}
