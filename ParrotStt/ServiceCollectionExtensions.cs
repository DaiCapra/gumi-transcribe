using Microsoft.Extensions.DependencyInjection;
using ParrotStt.Controllers;
using ParrotStt.Data;
using ParrotStt.Presentation;

namespace ParrotStt;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers every layer. Each layer registers its own services.</summary>
    public static IServiceCollection AddParrotStt(this IServiceCollection services)
    {
        return services
            .AddData()
            .AddControllers()
            .AddPresentation();
    }
}
