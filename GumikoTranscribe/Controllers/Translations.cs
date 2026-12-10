namespace GumikoTranscribe.Controllers;

/// <summary>
/// The languages the app's own text is translated to. Strings.resx holds US English, which is also shown for
/// any language without a translation. To add one, put a Strings.&lt;culture&gt;.resx beside it and its
/// culture name here. A neutral culture such as "de" also serves Windows set to de-AT or de-CH.
/// </summary>
public static class Translations
{
    /// <summary>US English first, then the rest A to Z by English name, as the App language list shows them.</summary>
    public static IReadOnlyList<string> Cultures { get; } =
        ["en-US", "zh-Hans", "nl", "fr", "de", "it", "ja", "ko", "pl", "pt-BR", "ru", "es", "sv"];
}
