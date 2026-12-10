using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Tests.Controllers;

public class LanguageOrderTests
{
    [Fact]
    public void Puts_English_First_Then_A_To_Z()
    {
        Assert.Equal(["English", "Afrikaans", "German"], LanguageOrder.EnglishFirst(["German", "English", "Afrikaans"], name => name));
    }
}
