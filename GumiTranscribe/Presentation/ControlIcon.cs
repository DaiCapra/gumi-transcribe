using System.Windows;
using System.Windows.Media;

namespace GumiTranscribe.Presentation;

/// <summary>
/// An icon drawn before a control's content, such as the globe on a language drop-down. Set it to a geometry from
/// Icons.xaml; templates that support it show nothing when it isn't set.
/// </summary>
public static class ControlIcon
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.RegisterAttached(
        "Data", typeof(Geometry), typeof(ControlIcon), new PropertyMetadata(null));

    public static Geometry? GetData(DependencyObject element) => (Geometry?)element.GetValue(DataProperty);

    public static void SetData(DependencyObject element, Geometry? value) => element.SetValue(DataProperty, value);
}
