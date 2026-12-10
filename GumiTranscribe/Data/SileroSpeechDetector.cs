using System.IO;
using static GumiTranscribe.Data.TranscribeNative;

namespace GumiTranscribe.Data;

/// <summary>
/// Detects speech with Silero VAD through transcribe.cpp. The model file ships next to the exe; it loads once,
/// on the first clip, and each clip gets its own cheap session.
/// </summary>
public sealed class SileroSpeechDetector(ISettingsStore settings, IAppLog log) : ISpeechDetector, IDisposable
{
    public const string ModelFile = "silero-vad-v6.2-F32.gguf";

    private readonly object _lock = new();
    private nint _model;
    private int _frameSamples;
    private bool _failed;

    public ISpeechStream? Open()
    {
        lock (_lock)
        {
            if (_failed || (_model == 0 && !Load()))
            {
                return null;
            }

            try
            {
                return SileroStream.Open(_model, _frameSamples);
            }
            catch (InvalidOperationException ex)
            {
                log.Write($"Speech detection is off: {ex.Message}");
                return null;
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_model != 0)
            {
                ModelFree(_model);
                _model = 0;
            }
        }
    }

    // Called under _lock. A failure is logged once and not retried.
    private unsafe bool Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, ModelFile);

        try
        {
            // The first load of any model decides whether the GPU backend is registered, so follow the setting.
            TranscribeCppTranscriber.Initialize(allowGpu: settings.Load().UseGpu, log);

            // On the GPU it is less accurate, and it is too small to gain anything there.
            var load = new ModelLoadParams();
            ModelLoadParamsInit(&load);
            load.Backend = BackendRequest.Cpu;

            var pathBytes = NullTerminatedUtf8(path);
            nint model;
            Status status;

            fixed (byte* pathPointer = pathBytes)
            {
                status = ModelLoadFile(pathPointer, &load, &model);
            }

            if (status != Status.Ok)
            {
                throw new InvalidOperationException($"could not load {ModelFile}: {StatusString(status)}");
            }

            var info = new VadInfo();
            VadInfoInit(&info);
            status = VadGetInfo(model, &info);

            if (status != Status.Ok || info.SampleRate != AudioSamples.WhisperSampleRate || info.FrameSamples <= 0)
            {
                ModelFree(model);
                throw new InvalidOperationException($"{ModelFile} is not a 16 kHz speech detector");
            }

            _model = model;
            _frameSamples = info.FrameSamples;

            return true;
        }
        catch (Exception ex)
        {
            log.Write($"Speech detection is off: {ex.Message}");
            _failed = true;

            return false;
        }
    }

    private sealed class SileroStream : ISpeechStream
    {
        private nint _session;

        private SileroStream(nint session, int frameSamples)
        {
            _session = session;
            FrameSamples = frameSamples;
        }

        public int FrameSamples { get; }

        public static unsafe SileroStream Open(nint model, int frameSamples)
        {
            nint session;
            var status = VadSessionInit(model, null, &session);

            if (status != Status.Ok)
            {
                throw new InvalidOperationException($"could not start: {StatusString(status)}");
            }

            return new SileroStream(session, frameSamples);
        }

        public unsafe float[] Feed(ReadOnlySpan<float> samples)
        {
            fixed (float* pcm = samples)
            {
                return Probabilities(VadStreamFeed(_session, pcm, samples.Length));
            }
        }

        public float[] Flush() => Probabilities(VadStreamFlush(_session));

        public void Dispose()
        {
            if (_session != 0)
            {
                VadSessionFree(_session);
                _session = 0;
            }
        }

        private unsafe float[] Probabilities(Status status)
        {
            if (status != Status.Ok)
            {
                throw new InvalidOperationException($"Speech detection failed: {StatusString(status)}.");
            }

            var result = new VadResult();
            VadResultInit(&result);
            VadGetResult(_session, &result);

            var probs = VadProbs(_session);

            return result.ProbCount == 0 || probs is null
                ? []
                : new ReadOnlySpan<float>(probs, result.ProbCount).ToArray();
        }
    }
}
