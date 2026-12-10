using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation;

namespace GumikoTranscribe.Tests.Presentation;

public class TranslatorTests
{
    [Fact]
    public void Reads_Text()
    {
        Assert.Equal(Strings.Tab_Settings, new Translator()[nameof(Strings.Tab_Settings)]);
    }

    [Fact]
    public void Refresh_Updates_Bindings()
    {
        var translator = new Translator();
        var changed = new List<string?>();
        translator.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        translator.Refresh();

        Assert.Equal(["Item[]"], changed);
    }

    [Fact]
    public void Refresh_Raises_Language_Changed()
    {
        var translator = new Translator();
        var raised = 0;
        translator.LanguageChanged += (_, _) => raised++;

        translator.Refresh();

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Xaml_Keys_Exist()
    {
        var missing = Directory.EnumerateFiles(PresentationFolder(), "*.xaml", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"\{loc:Text (\w+)\}").Select(match => match.Groups[1].Value))
            .Where(key => Strings.ResourceManager.GetString(key, CultureInfo.InvariantCulture) is null);

        Assert.Empty(missing);
    }

    private static string PresentationFolder([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "GumikoTranscribe", "Presentation");
}
