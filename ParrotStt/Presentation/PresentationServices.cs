using Microsoft.Extensions.DependencyInjection;
using ParrotStt.Presentation.History;
using ParrotStt.Presentation.HotKey;
using ParrotStt.Presentation.Log;
using ParrotStt.Presentation.Models;
using ParrotStt.Presentation.Settings;

namespace ParrotStt.Presentation;

public static class PresentationServices
{
    /// <summary>Windows, views and themes.</summary>
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        services.AddSingleton<MainWindow>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<ModelsViewModel>();
        services.AddSingleton<ActiveModelViewModel>();
        services.AddSingleton<HotKeyViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<LogViewModel>();

        return services;
    }
}
