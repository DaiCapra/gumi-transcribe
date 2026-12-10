namespace ParrotStt.Data;

/// <summary>Everything saved in settings.json. Add a property here to persist a new setting.</summary>
public sealed record AppSettings
{
    public string? ActiveModelId { get; init; }

    /// <summary>Hugging Face repository the model files are downloaded from, as "owner/name".</summary>
    public string ModelRepository { get; init; } = Data.ModelRepository.Default;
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
