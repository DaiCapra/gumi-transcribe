namespace GumikoTranscribe.Data;

/// <param name="Id">Windows' endpoint id. It stays the same across restarts, so it is what settings store.</param>
public sealed record AudioDevice(string Id, string Name);

/// <summary>The microphones Windows knows about. Only connected and enabled devices are listed.</summary>
public interface IAudioDevices
{
    IReadOnlyList<AudioDevice> List();

    /// <summary>The device Windows uses by default for recording, or null when there is none.</summary>
    AudioDevice? Default();
}
