namespace GumiTranscribe.Controllers;

/// <summary>How language lists are ordered: English first, as most people pick it, then the rest A to Z.</summary>
public static class LanguageOrder
{
    public const string English = "English";

    public static IEnumerable<string> EnglishFirst(IEnumerable<string> names) => EnglishFirst(names, name => name);

    /// <summary>Language codes, A to Z by English name, with no place kept for English.</summary>
    public static IReadOnlyList<string> ByEnglishName(IEnumerable<string> codes) =>
        codes.OrderBy(LanguageName.Of, StringComparer.CurrentCulture).ToList();

    public static IEnumerable<T> EnglishFirst<T>(IEnumerable<T> items, Func<T, string> name) => items
        .OrderBy(item => name(item) == English ? 0 : 1)
        .ThenBy(name, StringComparer.CurrentCulture);
}
