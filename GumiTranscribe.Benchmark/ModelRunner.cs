using System.Diagnostics;
using System.Text;
using GumiTranscribe.Data;
using Whisper.net;

namespace GumiTranscribe.Benchmark;

/// <param name="ProcessingSeconds">Time spent transcribing, without loading the model or the warm-up clip.</param>
public sealed record RunResult(IReadOnlyList<string> Transcripts, double AudioSeconds, double ProcessingSeconds)
{
    /// <summary>Seconds of audio transcribed per second of processing.</summary>
    public double RealTimeFactor => ProcessingSeconds > 0 ? AudioSeconds / ProcessingSeconds : 0;
}

public enum Engine
{
    WhisperNet,
    TranscribeCpp,
}

/// <summary>Transcribes clips with one model and times it.</summary>
public static class ModelRunner
{
    public static async Task<RunResult> RunAsync(
        Engine engine,
        string modelPath,
        IReadOnlyList<FleursClip> clips,
        int threads,
        bool gpu,
        Action<int, string> onClip,
        CancellationToken cancellationToken)
    {
        // Read up front, so only transcription is timed.
        var audio = clips.Select(clip => WaveFile.ReadSamples(clip.AudioPath)).ToList();

        return engine == Engine.WhisperNet
            ? await RunWhisperNetAsync(modelPath, clips, audio, threads, gpu, onClip, cancellationToken)
            : await RunTranscribeCppAsync(modelPath, clips, audio, threads, gpu, onClip, cancellationToken);
    }

    private static async Task<RunResult> RunTranscribeCppAsync(
        string modelPath,
        IReadOnlyList<FleursClip> clips,
        List<float[]> audio,
        int threads,
        bool gpu,
        Action<int, string> onClip,
        CancellationToken cancellationToken)
    {
        using var transcriber = new TranscribeCppTranscriber(threads: threads);
        await transcriber.LoadAsync(modelPath, gpu ? Accelerator.Gpu : Accelerator.Cpu, cancellationToken);

        if (gpu && !transcriber.UsesGpu)
        {
            throw new InvalidOperationException("The model did not load on the GPU.");
        }

        return await TimeAsync(clips, audio, samples => transcriber.TranscribeAsync(samples, "en", cancellationToken), onClip);
    }

    private static async Task<RunResult> RunWhisperNetAsync(
        string modelPath,
        IReadOnlyList<FleursClip> clips,
        List<float[]> audio,
        int threads,
        bool gpu,
        Action<int, string> onClip,
        CancellationToken cancellationToken)
    {
        using var factory = WhisperFactory.FromPath(modelPath, new WhisperFactoryOptions { UseGpu = gpu });
        await using var processor = factory.CreateBuilder()
            .WithLanguage("en")
            .WithThreads(threads)
            .Build();

        return await TimeAsync(clips, audio, samples => TranscribeAsync(processor, samples, cancellationToken), onClip);
    }

    private static async Task<RunResult> TimeAsync(
        IReadOnlyList<FleursClip> clips,
        List<float[]> audio,
        Func<float[], Task<string>> transcribe,
        Action<int, string> onClip)
    {
        // The first clip is slower while buffers are allocated and caches warm up.
        await transcribe(audio[0]);

        var transcripts = new List<string>(clips.Count);
        var processing = TimeSpan.Zero;

        foreach (var samples in audio)
        {
            var started = Stopwatch.GetTimestamp();
            var text = await transcribe(samples);
            processing += Stopwatch.GetElapsedTime(started);

            transcripts.Add(text);
            onClip(transcripts.Count, text);
        }

        return new RunResult(transcripts, clips.Sum(clip => clip.Seconds), processing.TotalSeconds);
    }

    private static async Task<string> TranscribeAsync(WhisperProcessor processor, float[] samples, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();

        await foreach (var segment in processor.ProcessAsync(samples, cancellationToken))
        {
            text.Append(segment.Text);
        }

        return text.ToString().Trim();
    }
}
