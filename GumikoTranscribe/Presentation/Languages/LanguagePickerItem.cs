using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Languages;

/// <summary>
/// One language the picker offers. A null Key is the catch-all choice, such as Auto or All languages:
/// it stays at the top and is left out while searching. DividerAfter draws a line below the item,
/// shown only while not searching. Search matches Name and EnglishName.
/// </summary>
public sealed record LanguagePickerItem(string? Key, string Name, bool DividerAfter = false, string? EnglishName = null)
{
    /// <summary>A language in its own name, with the divider after English, which the lists put first.</summary>
    public static LanguagePickerItem Language(string? key, string name, string englishName) =>
        new(key, name, DividerAfter: englishName == LanguageOrder.English, EnglishName: englishName);

    public bool Matches(string search) =>
        Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || (EnglishName?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);
}

/// <summary>One row in the picker's open list.</summary>
public sealed record LanguagePickerOption(string? Key, string Name, bool IsSelected, bool ShowsDivider);
