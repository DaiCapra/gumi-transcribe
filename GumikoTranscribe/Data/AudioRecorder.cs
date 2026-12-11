using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GumikoTranscribe.Data;

/// <summary>
/// Records from a microphone with WASAPI in shared mode, in the device's own format, converting to 16 kHz as it
/// goes. The microphone can stay open for a while after a clip, so the next one starts at once.
/// </summary>
public sealed class AudioRecorder : IAudioRecorder, IDisposable
{
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();

    // The open microphone, recording a clip or idle between clips.
    private Stream? _stream;

    // Closes an idle stream once KeepOpen has passed.
    private Timer? _closeTimer;

    public event Action<float>? Level;

    public event Action<float[]>? Samples;

    public TimeSpan KeepOpen { get; set; }

    public bool IsRecording
    {
        get
        {
            lock (_lock)
            {
                return _stream?.Clip is not null;
            }
        }
    }

    public void Start(string? deviceId)
    {
        Stream? stale = null;

        try
        {
            lock (_lock)
            {
                if (_stream?.Clip is not null)
                {
                    throw new InvalidOperationException("Already recording.");
                }

                CancelClose();
                var device = OpenDevice(deviceId);

                if (_stream is { IsFailed: false } open && open.DeviceId == device.ID)
                {
                    device.Dispose();
                }
                else
                {
                    stale = _stream;
                    _stream = null;
                    _stream = Stream.Open(device, level => Level?.Invoke(level), samples => Samples?.Invoke(samples));
                }

                _stream.Clip = new Clip(_stream.SampleRate);
            }
        }
        finally
        {
            // Not under the lock: closing waits for the capture thread.
            stale?.Close();
        }
    }

    public float[] Stop()
    {
        Stream stream;
        Clip clip;
        var keepOpen = KeepOpen;

        lock (_lock)
        {
            stream = _stream is { Clip: { } current } ? _stream : throw new InvalidOperationException("Not recording.");
            clip = current;
            stream.Clip = null;

            if (keepOpen > TimeSpan.Zero && !stream.IsFailed)
            {
                Timer closing = null!;
                closing = new Timer(_ => CloseIdle(stream, closing));
                closing.Change(keepOpen, Timeout.InfiniteTimeSpan);
                _closeTimer = closing;

                return clip.Finish();
            }

            _stream = null;
        }

        // Not under the lock: waiting for the capture thread to finish must not block IsRecording.
        var error = stream.Close();

        if (error is not null)
        {
            throw new AudioDeviceException("The microphone stopped working while recording.", error);
        }

        return clip.Finish();
    }

    public void Dispose()
    {
        Stream? stream;

        lock (_lock)
        {
            CancelClose();
            stream = _stream;
            _stream = null;
        }

        stream?.Close();
    }

    // Under _lock.
    private void CancelClose()
    {
        _closeTimer?.Dispose();
        _closeTimer = null;
    }

    private void CloseIdle(Stream stream, Timer timer)
    {
        lock (_lock)
        {
            // A clip started since: this timer was cancelled, though it may already have been on its way.
            if (_closeTimer != timer || _stream != stream)
            {
                return;
            }

            CancelClose();
            _stream = null;
        }

        stream.Close();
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

    /// <summary>
    /// One clip's audio, already at 16 kHz. Each has its own buffer and resampler, so audio that arrives late
    /// can't leak into the next clip.
    /// </summary>
    private sealed class Clip(int sampleRate)
    {
        private readonly StreamResampler _resampler = new(sampleRate);
        private readonly List<float> _samples = [];
        private bool _finished;

        /// <summary>Resamples and keeps <paramref name="mono"/>; returns the new samples, or null once finished.</summary>
        public float[]? Add(float[] mono)
        {
            lock (_samples)
            {
                if (_finished)
                {
                    return null;
                }

                var resampled = _resampler.Process(mono);
                _samples.AddRange(resampled);

                return resampled;
            }
        }

        /// <summary>Returns the clip; audio added after this is dropped.</summary>
        public float[] Finish()
        {
            lock (_samples)
            {
                _finished = true;

                return _samples.ToArray();
            }
        }
    }

    /// <summary>An open microphone. Its audio goes to <see cref="Clip"/>, or nowhere while that is null.</summary>
    private sealed class Stream
    {
        private readonly MMDevice _device;
        private readonly WasapiRecorder _capture;
        private readonly SampleFormat _format;
        private readonly Action<float> _level;
        private readonly Action<float[]> _samplesAdded;
        private readonly ManualResetEventSlim _stopped = new(false);
        private Exception? _error;
        private volatile Clip? _clip;
        private volatile bool _failed;

        private Stream(MMDevice device, WasapiRecorder capture, SampleFormat format, Action<float> level, Action<float[]> samplesAdded)
        {
            _device = device;
            _capture = capture;
            _format = format;
            _level = level;
            _samplesAdded = samplesAdded;
            DeviceId = device.ID;
        }

        public string DeviceId { get; }

        public int SampleRate => _format.SampleRate;

        /// <summary>The device stopped on its own, such as when it was unplugged, so it can't record again.</summary>
        public bool IsFailed => _failed;

        public Clip? Clip
        {
            get => _clip;
            set => _clip = value;
        }

        public static Stream Open(MMDevice device, Action<float> level, Action<float[]> samplesAdded)
        {
            WasapiRecorder? capture = null;

            try
            {
                capture = new WasapiRecorderBuilder()
                    .WithDevice(device)
                    .WithSharedMode()
                    .Build();
                var stream = new Stream(device, capture, ToSampleFormat(capture.WaveFormat), level, samplesAdded);

                capture.DataAvailable += stream.OnDataAvailable;
                capture.RecordingStopped += stream.OnRecordingStopped;
                capture.StartRecording();

                return stream;
            }
            catch (Exception ex)
            {
                capture?.Dispose();
                device.Dispose();

                throw ex as AudioDeviceException
                    ?? new AudioDeviceException($"Could not start recording: {ex.Message}", ex);
            }
        }

        /// <summary>Stops the device and lets it go. Returns why it failed, if it did.</summary>
        public Exception? Close()
        {
            _capture.StopRecording();
            _stopped.Wait(_stopTimeout);

            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            _capture.Dispose();
            _device.Dispose();

            // _stopped is left to the GC: after a stop timeout the capture thread may still call Set() on it.
            return _error;
        }

        private void OnDataAvailable(ReadOnlySpan<byte> data, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
        {
            var clip = _clip;

            // Idle between clips: the device stays open, the audio goes nowhere.
            if (clip is null)
            {
                return;
            }

            // A silent packet's bytes are not guaranteed to be zero; Windows only promises the length.
            var mono = (flags & AudioClientBufferFlags.Silent) != 0
                ? new float[data.Length / _format.BlockAlign]
                : AudioSamples.ToMono(data, _format);

            // Resampled as it arrives, so listeners can work on the clip while it is recorded.
            if (clip.Add(mono) is not { } resampled)
            {
                return;
            }

            _level(AudioSamples.Rms(mono));
            _samplesAdded(resampled);
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            _error = e.Exception;
            _failed = true;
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
