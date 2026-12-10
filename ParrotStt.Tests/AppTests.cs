namespace ParrotStt.Tests;

public class AppTests
{
    [Fact]
    public void App_LivesInTheParrotSttAssembly()
    {
        Assert.Equal("ParrotStt", typeof(App).Assembly.GetName().Name);
    }
}
