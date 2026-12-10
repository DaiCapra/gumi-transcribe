using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GumikoTranscribe.Data;

/// <summary>Records from a microphone with WASAPI in shared mode, in the device's own format, and converts on stop.</summary>
public sealed class AudioRecorder : IAudioRecorder, IDisposable
{
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private Recording? _recording;

    public event Action<float>? Level;

    public event Action<float[]>? Samples;

    public bool IsRecording
    {
        get
        {
            lock (_lock)
            {
                return _recording is not null;
            }
        }
    }

    public void Start(string? deviceId)
    {
        lock (_lock)
        {
            if (_recording is not null)
            {
                throw new InvalidOperationException("Already recording.");
            }

            _recording = Recording.Start(OpenDevice(deviceId), level => Level?.Invoke(level), samples => Samples?.Invoke(samples));
        }
    }

    public float[] Stop()
    {
        Recording recording;

        lock (_lock)
        {
            recording = _recording ?? throw new InvalidOperationException("Not recording.");
            _recording = null;
        }

        // Not under the lock: waiting for the capture thread to finish must not block IsRecording.
        return recording.Stop();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _recording?.Dispose();
            _recording = null;
        }
    }

    private static MMDevice OpenDevice(string? deviceId)
    {
        using var enumerator = new MMDeviceEnumerator();

        if (deviceId is null)
        {
            return AudioDevices.DefaultMicrophone(enumerator)
                ?? throw new AudioDeviceException("No microphone is connected.");
        }

        const string notConnected = "The selected microphone is not connected.";
        MMDevice device;

        try
        {
            device = enumerator.GetDevice(deviceId);
        }
        catch (Exception ex)
        {
            throw new AudioDeviceException(notConnected, ex);
        }

        if (device.State != DeviceState.Active)
        {
            device.Dispose();
            throw new AudioDeviceException(notConnected);
        }

        return device;
    }

    /// <summary>One capture session. Each has its own buffer, so a late callback can't leak into the next clip.</summary>
    private sealed class Recording : IDisposable
    {
        private readonly MMDevice _device;
        private readonly WasapiRecorder _capture;
        private readonly SampleFormat _format;
        private readonly Action<float> _level;
        private readonly Action<float[]> _samplesAdded;
        private readonly StreamResampler _resampler;

        // Already at 16 kHz.
        private readonly List<float> _samples = [];
        private readonly ManualResetEventSlim _stopped = new(false);
        private Exception? _error;

        private Recording(MMDevice device, WasapiRecorder capture, SampleFormat format, Action<float> level, Action<float[]> samplesAdded)
        {
            _device = device;
            _capture = capture;
            _format = format;
            _level = level;
            _samplesAdded = samplesAdded;
            _resampler = new StreamResampler(format.SampleRate);
        }

        public static Recording Start(MMDevice device, Action<float> level, Action<float[]> samplesAdded)
        {
            WasapiRecorder? capture = null;

            try
            {
                capture = new WasapiRecorderBuilder()
                    .WithDevice(device)
                    .WithSharedMode()
                    .Build();
                var recording = new Recording(device, capture, ToSampleFormat(capture.WaveFormat), level, samplesAdded);

                capture.DataAvailable += recording.OnDataAvailable;
                capture.RecordingStopped += recording.OnRecordingStopped;
                capture.StartRecording();

                return recording;
            }
            catch (Exception ex)
            {
                capture?.Dispose();
                device.Dispose();

                throw ex as AudioDeviceException
                    ?? new AudioDeviceException($"Could not start recording: {ex.Message}", ex);
            }
        }

        public float[] Stop()
        {
            _capture.StopRecording();
            _stopped.Wait(_stopTimeout);
            Dispose();

            if (_error is not null)
            {
                throw new AudioDeviceException("The microphone stopped working while recording.", _error);
            }

            lock (_samples)
            {
                return _samples.ToArray();
            }
        }

        public void Dispose()
        {
            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            _capture.Dispose();
            _device.Dispose();

            // _stopped is left to the GC: after a stop timeout the capture thread may still call Set() on it.
        }

        private void OnDataAvailable(ReadOnlySpan<byte> data, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
        {
            // A silent packet's bytes are not guaranteed to be zero; Windows only promises the length.
            var mono = (flags & AudioClientBufferFlags.Silent) != 0
                ? new float[data.Length / _format.BlockAlign]
                : AudioSamples.ToMono(data, _format);

            // Resampled as it arrives, so listeners can work on the clip while it is recorded.
            var resampled = _resampler.Process(mono);

            lock (_samples)
            {
                _samples.AddRange(resampled);
            }

            _level(AudioSamples.Rms(mono));
            _samplesAdded(resampled);
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            _error = e.Exception;
            _stopped.Set();
        }

        private static SampleFormat ToSampleFormat(WaveFormat format)
        {
            var encoding = format switch
            {
                { Encoding: WaveFormatEncoding.IeeeFloat } => SampleEncoding.Float,
                { Encoding: WaveFormatEncoding.Pcm } => SampleEncoding.Pcm,
                WaveFormatExtensible { SubFormat: var sub } when sub == AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT => SampleEncoding.Float,
                WaveFormatExtensible { SubFormat: var sub } when sub == AudioMediaSubtypes.MEDIASUBTYPE_PCM => SampleEncoding.Pcm,
                _ => throw new AudioDeviceException($"The microphone records in an unsupported format ({format})."),
            };

            return new SampleFormat(encoding, format.BitsPerSample, format.Channels, format.SampleRate);
        }
    }
}
