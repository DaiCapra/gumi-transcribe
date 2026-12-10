using System.Globalization;

namespace GumiTranscribe.Presentation.Models;

/// <summary>English names for the language codes the models list, such as "sv" for Swedish.</summary>
public static class LanguageName
{
    // Codes Windows does not name: Whisper's own code for Javanese, and Cantonese.
    private static readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jw"] = "Javanese",
        ["yue"] = "Cantonese",
    };

    public static string Of(string code)
    {
        if (_names.TryGetValue(code, out var name))
        {
            return name;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(code, predefinedOnly: true);

            return culture.EnglishName;
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    /// <summary>The names of all the codes, A to Z.</summary>
    public static IReadOnlyList<string> All(IEnumerable<string> codes) =>
        codes.Select(Of).Order(StringComparer.CurrentCulture).ToList();
}
