using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ParrotStt.Data;

public static class DataServices
{
    /// <summary>Storage and outside-world access: settings, files, audio devices, speech models.</summary>
    public static IServiceCollection AddData(this IServiceCollection services)
    {
        services.AddSingleton(AppPaths.Default);
        services.AddSingleton<HttpClient>();
        services.AddSingleton<IModelBenchmarks>(_ => ModelBenchmarks.FromEmbeddedFile());
        services.AddSingleton<IModelCatalog, ModelCatalog>();
        services.AddSingleton<IModelStore, ModelStore>();
        services.AddSingleton<IModelDownloader, ModelDownloader>();
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<IAppLog>(_ => new AppLog());
        services.AddSingleton<IFolderOpener, FolderOpener>();
        services.AddSingleton<IAudioDevices, AudioDevices>();
        services.AddSingleton<IAudioRecorder, AudioRecorder>();
        services.AddSingleton<ITranscriber, TranscribeCppTranscriber>();
        services.AddSingleton<IKeyboardHook, KeyboardHook>();
        services.AddSingleton<ICrashLog>(provider => new CrashLog(provider.GetRequiredService<AppPaths>()));

        return services;
    }
}
