namespace GumiTranscribe.Presentation.Languages;

/// <summary>
/// One language the picker offers. A null Key is the catch-all choice, such as Auto or All languages:
/// it stays at the top and is left out while searching. DividerAfter draws a line below the item,
/// shown only while not searching.
/// </summary>
public sealed record LanguagePickerItem(string? Key, string Name, bool DividerAfter = false);

/// <summary>One row in the picker's open list.</summary>
public sealed record LanguagePickerOption(string? Key, string Name, bool IsSelected, bool ShowsDivider);
