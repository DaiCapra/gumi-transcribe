using Microsoft.Extensions.DependencyInjection;

namespace GumikoTranscribe.Controllers;

public static class ControllersServices
{
    /// <summary>Application logic that coordinates the data layer for the presentation layer.</summary>
    public static IServiceCollection AddControllers(this IServiceCollection services)
    {
        services.AddSingleton<IModelsController, ModelsController>();
        services.AddSingleton<ISettingsController, SettingsController>();
        services.AddSingleton<ILogController, LogController>();
        services.AddSingleton<IHotKeyController, HotKeyController>();
        services.AddSingleton<IDictationController, DictationController>();
        services.AddSingleton<ISoundsController, SoundsController>();
        services.AddSingleton<IHistoryController, HistoryController>();
        services.AddSingleton<IUpdateController, UpdateController>();
        services.AddSingleton<IWordsController, WordsController>();

        return services;
    }
}
