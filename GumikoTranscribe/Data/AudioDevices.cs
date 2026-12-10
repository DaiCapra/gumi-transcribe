using NAudio.CoreAudioApi;

namespace GumikoTranscribe.Data;

public sealed class AudioDevices : IAudioDevices
{
    public IReadOnlyList<AudioDevice> List()
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = new List<AudioDevice>();

        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (device)
            {
                devices.Add(ToAudioDevice(device));
            }
        }

        return devices;
    }

    public AudioDevice? Default()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = DefaultMicrophone(enumerator);

        return device is null ? null : ToAudioDevice(device);
    }

    private static AudioDevice ToAudioDevice(MMDevice device) => new(device.ID, device.FriendlyName);

    /// <summary>The Windows default microphone, or null when none is connected. The caller disposes it.</summary>
    internal static MMDevice? DefaultMicrophone(MMDeviceEnumerator enumerator) =>
        enumerator.TryGetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia, out var device) ? device : null;
}
