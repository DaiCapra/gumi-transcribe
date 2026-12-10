namespace ParrotStt.Data;

/// <summary>Everything saved in settings.json. Add a property here to persist a new setting.</summary>
public sealed record AppSettings
{
    public string? ActiveModelId { get; init; }

    /// <summary>Hugging Face repository the model files are downloaded from, as "owner/name".</summary>
    public string ModelRepository { get; init; } = Data.ModelRepository.Default;

    /// <summary>The combination held to record.</summary>
    public HotKey HotKey { get; init; } = HotKey.Default;

    /// <summary>Endpoint id of the microphone to record from, or null for the Windows default.</summary>
    public string? MicrophoneId { get; init; }
}

public interface ISettingsStore
{
    /// <summary>Returns the saved settings, or defaults when the file is missing or unreadable.</summary>
    AppSettings Load();

    void Save(AppSettings settings);

    /// <summary>
    /// Changes the settings in one step and saves them. Use this instead of Load then Save,
    /// so two changes made at the same time cannot overwrite each other.
    /// </summary>
    AppSettings Update(Func<AppSettings, AppSettings> change);
}
