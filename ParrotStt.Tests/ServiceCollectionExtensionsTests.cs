using Microsoft.Extensions.DependencyInjection;
using ParrotStt.Controllers;
using ParrotStt.Presentation;

namespace ParrotStt.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_Main_Window()
    {
        var services = new ServiceCollection().AddParrotStt();

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(MainWindow));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void Resolves_Models_Controller()
    {
        using var provider = new ServiceCollection().AddParrotStt().BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IModelsController>());
    }
}
