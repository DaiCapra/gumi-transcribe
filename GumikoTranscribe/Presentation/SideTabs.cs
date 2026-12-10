using System.Windows;

namespace GumikoTranscribe.Presentation;

/// <summary>Extra content for the SideTabControl style.</summary>
public static class SideTabs
{
    /// <summary>Content pinned to the bottom of the tab strip, below the tabs.</summary>
    public static readonly DependencyProperty FooterProperty = DependencyProperty.RegisterAttached(
        "Footer", typeof(object), typeof(SideTabs));

    public static object? GetFooter(DependencyObject element) => element.GetValue(FooterProperty);

    public static void SetFooter(DependencyObject element, object? value) => element.SetValue(FooterProperty, value);
}
