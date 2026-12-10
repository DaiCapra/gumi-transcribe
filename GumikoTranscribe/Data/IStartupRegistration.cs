namespace GumikoTranscribe.Data;

/// <summary>Whether Windows starts the app when the user signs in.</summary>
public interface IStartupRegistration
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}
