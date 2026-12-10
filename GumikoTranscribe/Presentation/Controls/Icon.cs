using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace GumikoTranscribe.Presentation.Controls;

/// <summary>
/// A Segoe Fluent Icons glyph from Icons.xaml, drawn as large as fits the element and centered in it. It takes its
/// color from Foreground, which it inherits like text does.
/// </summary>
public class Icon : FrameworkElement
{
    /// <summary>Size used when no Width, Height or stretching says otherwise.</summary>
    private const double DefaultSize = 16;

    private static readonly Typeface _typeface = new(
        new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(Icon), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(Icon), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public string? Glyph
    {
        get => (string?)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(
        Math.Min(DefaultSize, availableSize.Width),
        Math.Min(DefaultSize, availableSize.Height));

    // The font puts each glyph's em square wholly above the baseline, so the baseline goes at the square's bottom.
    protected override void OnRender(DrawingContext drawingContext)
    {
        var size = Math.Min(ActualWidth, ActualHeight);

        if (string.IsNullOrEmpty(Glyph) || size <= 0)
        {
            return;
        }

        var text = new FormattedText(
            Glyph,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            _typeface,
            size,
            Foreground ?? Brushes.Black,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        var left = (ActualWidth - size) / 2;
        var top = (ActualHeight - size) / 2;

        drawingContext.DrawText(text, new Point(left + (size - text.WidthIncludingTrailingWhitespace) / 2, top + size - text.Baseline));
    }
}
