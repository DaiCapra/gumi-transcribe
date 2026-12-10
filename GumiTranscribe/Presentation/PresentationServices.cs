using Microsoft.Extensions.DependencyInjection;
using GumiTranscribe.Presentation.History;
using GumiTranscribe.Presentation.HotKey;
using GumiTranscribe.Presentation.Log;
using GumiTranscribe.Presentation.Models;
using GumiTranscribe.Presentation.Overlay;
using GumiTranscribe.Presentation.Settings;
using GumiTranscribe.Presentation.Update;

namespace GumiTranscribe.Presentation;

public static class PresentationServices
{
    /// <summary>Windows, views and themes.</summary>
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        services.AddSingleton<MainWindow>();
        services.AddSingleton<IDialogs, Dialogs>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<ModelsViewModel>();
        services.AddSingleton<ActiveModelViewModel>();
        services.AddSingleton<HotKeyViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<SoundsViewModel>();
        services.AddSingleton<LogViewModel>();
        services.AddSingleton<RecordingOverlay>();
        services.AddSingleton<RecordingOverlayViewModel>();
        services.AddSingleton<UpdateViewModel>();

        return services;
    }
}
