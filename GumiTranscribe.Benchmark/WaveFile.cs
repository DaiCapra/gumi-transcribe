namespace GumiTranscribe.Benchmark;

/// <summary>
/// Reads 16 kHz mono WAV as float samples, from 32-bit float (FLEURS) or 16-bit PCM.
/// Whisper.net's own reader takes only 16-bit PCM.
/// </summary>
public static class WaveFile
{
    private const int SampleRate = 16000;
    private const ushort Pcm = 1;
    private const ushort Float = 3;
    private const ushort Extensible = 0xFFFE;

    public static float[] ReadSamples(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));

        if (new string(reader.ReadChars(4)) != "RIFF")
        {
            throw new InvalidDataException($"{path} is not a WAV file.");
        }

        reader.ReadUInt32();

        if (new string(reader.ReadChars(4)) != "WAVE")
        {
            throw new InvalidDataException($"{path} is not a WAV file.");
        }

        ushort format = 0;
        ushort bits = 0;

        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadUInt32();
            var next = reader.BaseStream.Position + size + (size % 2);

            if (id == "fmt ")
            {
                format = reader.ReadUInt16();
                var channels = reader.ReadUInt16();
                var rate = reader.ReadUInt32();
                reader.ReadUInt32();
                reader.ReadUInt16();
                bits = reader.ReadUInt16();

                if (format == Extensible)
                {
                    reader.ReadUInt16();
                    reader.ReadUInt16();
                    reader.ReadUInt32();
                    format = reader.ReadUInt16();
                }

                if (channels != 1 || rate != SampleRate)
                {
                    throw new InvalidDataException($"{path} is {channels} channels at {rate} Hz; expected mono at {SampleRate} Hz.");
                }
            }
            else if (id == "data")
            {
                return (format, bits) switch
                {
                    (Float, 32) => ReadFloats(reader, size),
                    (Pcm, 16) => ReadShorts(reader, size),
                    _ => throw new InvalidDataException($"{path} has format {format} at {bits} bits; expected 32-bit float or 16-bit PCM."),
                };
            }

            reader.BaseStream.Position = next;
        }

        throw new InvalidDataException($"{path} has no audio data.");
    }

    private static float[] ReadFloats(BinaryReader reader, uint size)
    {
        var samples = new float[size / 4];

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = reader.ReadSingle();
        }

        return samples;
    }

    private static float[] ReadShorts(BinaryReader reader, uint size)
    {
        var samples = new float[size / 2];

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = reader.ReadInt16() / 32768f;
        }

        return samples;
    }
}
