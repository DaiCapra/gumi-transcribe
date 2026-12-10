using GumikoTranscribe.Benchmark;

namespace GumikoTranscribe.Tests.Benchmark;

public class WaveFileTests
{
    [Fact]
    public void Reads_Float_Wave()
    {
        var samples = Read(format: 3, bits: 32, writer => writer.Write(0.5f));

        Assert.Equal([0.5f], samples);
    }

    [Fact]
    public void Reads_Pcm_Wave()
    {
        var samples = Read(format: 1, bits: 16, writer => writer.Write((short)-16384));

        Assert.Equal([-0.5f], samples);
    }

    [Fact]
    public void Rejects_Stereo()
    {
        Assert.Throws<InvalidDataException>(() => Read(format: 1, bits: 16, writer => writer.Write((short)0), channels: 2));
    }

    private static float[] Read(ushort format, ushort bits, Action<BinaryWriter> writeData, ushort channels = 1)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                var data = new MemoryStream();
                writeData(new BinaryWriter(data));

                writer.Write("RIFF"u8);
                writer.Write(0u);
                writer.Write("WAVE"u8);
                writer.Write("fmt "u8);
                writer.Write(16u);
                writer.Write(format);
                writer.Write(channels);
                writer.Write(16000u);
                writer.Write(16000u * bits / 8);
                writer.Write((ushort)(bits / 8));
                writer.Write(bits);
                writer.Write("data"u8);
                writer.Write((uint)data.Length);
                writer.Write(data.ToArray());
            }

            return WaveFile.ReadSamples(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
