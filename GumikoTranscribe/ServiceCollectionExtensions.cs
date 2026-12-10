using Microsoft.Extensions.DependencyInjection;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;
using GumikoTranscribe.Presentation;

namespace GumikoTranscribe;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers every layer. Each layer registers its own services.</summary>
    public static IServiceCollection AddGumikoTranscribe(this IServiceCollection services)
    {
        return services
            .AddData()
            .AddControllers()
            .AddPresentation();
    }
}
