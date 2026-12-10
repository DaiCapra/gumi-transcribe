using System.Globalization;

namespace GumikoTranscribe.Controllers;

/// <summary>
/// Names for the language codes the models list, such as "sv": in English ("Swedish"), for logs, sorting and
/// search, and in the language itself ("Svenska"), for showing.
/// </summary>
public static class LanguageName
{
    // Codes Windows does not name (Whisper's own code for Javanese, Cantonese and Haitian Creole), and Indonesian,
    // which Windows calls just "Indonesia" in its own language.
    private static readonly Dictionary<string, (string English, string Native)> _names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ht"] = ("Haitian Creole", "Kreyòl ayisyen"),
        ["id"] = ("Indonesian", "Bahasa Indonesia"),
        ["jw"] = ("Javanese", "Basa Jawa"),
        ["yue"] = ("Cantonese", "粵語"),
    };

    /// <summary>The English name, such as "Swedish", or the code when Windows doesn't know it.</summary>
    public static string Of(string code) =>
        _names.TryGetValue(code, out var names) ? names.English : Culture(code)?.EnglishName ?? code;

    /// <summary>The name in the language itself, such as "Svenska", or the code when Windows doesn't know it.</summary>
    public static string NativeOf(string code)
    {
        if (_names.TryGetValue(code, out var names))
        {
            return names.Native;
        }

        var culture = Culture(code);

        // Many languages write their own name in lower case, as "svenska"; a list shows it capitalized.
        return culture is null || culture.NativeName.Length == 0
            ? code
            : char.ToUpper(culture.NativeName[0], culture) + culture.NativeName[1..];
    }

    private static CultureInfo? Culture(string code)
    {
        try
        {
            return CultureInfo.GetCultureInfo(code, predefinedOnly: true);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
