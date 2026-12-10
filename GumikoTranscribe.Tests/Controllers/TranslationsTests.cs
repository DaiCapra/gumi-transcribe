using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Tests.Controllers;

public class TranslationsTests
{
    public static TheoryData<string> Cultures => new(Translations.Cultures.Where(culture => culture != "en-US"));

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Translates_Every_String(string culture)
    {
        var missing = English().Keys.Except(Translated(culture).Keys);

        Assert.Empty(missing);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Keeps_Placeholders(string culture)
    {
        var translated = Translated(culture);
        var wrong = English()
            .Where(english => translated.TryGetValue(english.Key, out var value)
                && !Placeholders(value).SetEquals(Placeholders(english.Value)))
            .Select(english => english.Key);

        Assert.Empty(wrong);
    }

    private static Dictionary<string, string> English() => Read(CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Translated(string culture) => Read(CultureInfo.GetCultureInfo(culture));

    private static Dictionary<string, string> Read(CultureInfo culture) =>
        (Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"No translation for {culture.Name}."))
        .Cast<DictionaryEntry>()
        .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    private static HashSet<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+(:[^}]*)?\}").Select(match => match.Value).ToHashSet();
}
