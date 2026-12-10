using Microsoft.Extensions.DependencyInjection;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation;

namespace GumiTranscribe.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_Main_Window()
    {
        var services = new ServiceCollection().AddGumiTranscribe();

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(MainWindow));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void Resolves_Models_Controller()
    {
        using var provider = new ServiceCollection().AddGumiTranscribe().BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IModelsController>());
    }
}
