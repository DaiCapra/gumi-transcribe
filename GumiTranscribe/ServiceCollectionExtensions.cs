using Microsoft.Extensions.DependencyInjection;
using GumiTranscribe.Controllers;
using GumiTranscribe.Data;
using GumiTranscribe.Presentation;

namespace GumiTranscribe;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers every layer. Each layer registers its own services.</summary>
    public static IServiceCollection AddGumiTranscribe(this IServiceCollection services)
    {
        return services
            .AddData()
            .AddControllers()
            .AddPresentation();
    }
}
