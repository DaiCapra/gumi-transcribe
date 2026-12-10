using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation;
using NSubstitute;

namespace GumikoTranscribe.Tests.Presentation;

public sealed class StartupPromptTests
{
    private readonly ISettingsController _settings = Substitute.For<ISettingsController>();
    private readonly IDialogs _dialogs = Substitute.For<IDialogs>();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Saves_Answer(bool answer)
    {
        _dialogs.Confirm(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>()).Returns(answer);

        await new StartupPrompt(_settings, _dialogs).AskAsync();

        await _settings.Received(1).SetStartWithWindowsAsync(answer);
    }
}
