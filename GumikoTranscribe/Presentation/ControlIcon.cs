using System.Windows;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// An icon drawn before a control's content, such as the globe on a language drop-down. Set it to a glyph from
/// Icons.xaml; templates that support it show nothing when it isn't set.
/// </summary>
public static class ControlIcon
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.RegisterAttached(
        "Glyph", typeof(string), typeof(ControlIcon), new PropertyMetadata(null));

    public static string? GetGlyph(DependencyObject element) => (string?)element.GetValue(GlyphProperty);

    public static void SetGlyph(DependencyObject element, string? value) => element.SetValue(GlyphProperty, value);
}
