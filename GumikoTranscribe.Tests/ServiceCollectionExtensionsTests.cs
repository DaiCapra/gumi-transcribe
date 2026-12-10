using Microsoft.Extensions.DependencyInjection;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation;

namespace GumikoTranscribe.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_Main_Window()
    {
        var services = new ServiceCollection().AddGumikoTranscribe();

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(MainWindow));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void Resolves_Models_Controller()
    {
        using var provider = new ServiceCollection().AddGumikoTranscribe().BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IModelsController>());
    }
}
