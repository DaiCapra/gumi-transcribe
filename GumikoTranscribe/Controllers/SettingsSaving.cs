using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>Saving a setting the way the controllers do it, shared by them.</summary>
internal static class SettingsSaving
{
    /// <summary>Saves a change off the caller's thread, then logs <paramref name="message"/>.</summary>
    public static Task SaveAsync(this ISettingsStore settings, IAppLog log, Func<AppSettings, AppSettings> change, string message) =>
        Task.Run(() =>
        {
            settings.Update(change);
            log.Write(message);
        });
}
