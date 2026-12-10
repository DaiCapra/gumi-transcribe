using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// Shows <see cref="PopupContent"/> below its content while the mouse is over it. Unlike a tooltip,
/// the popup stays open while the mouse is over the popup too, so it can hold a list to scroll.
/// </summary>
[TemplatePart(Name = PopupPart, Type = typeof(Popup))]
public sealed class HoverPopup : ContentControl
{
    private const string PopupPart = "PART_Popup";

    // Time to move the mouse from the content onto the popup before the popup closes.
    private static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(150);

    public static readonly DependencyProperty PopupContentProperty = DependencyProperty.Register(
        nameof(PopupContent), typeof(object), typeof(HoverPopup));

    public static readonly DependencyProperty IsPopupEnabledProperty = DependencyProperty.Register(
        nameof(IsPopupEnabled), typeof(bool), typeof(HoverPopup), new PropertyMetadata(true, OnIsPopupEnabledChanged));

    private readonly DispatcherTimer _closeTimer;
    private Popup? _popup;

    static HoverPopup()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(HoverPopup), new FrameworkPropertyMetadata(typeof(HoverPopup)));
    }

    public HoverPopup()
    {
        _closeTimer = new DispatcherTimer { Interval = CloseDelay };
        _closeTimer.Tick += (_, _) => CloseUnlessHovered();
    }

    public object? PopupContent
    {
        get => GetValue(PopupContentProperty);
        set => SetValue(PopupContentProperty, value);
    }

    /// <summary>False to show only the content, with no popup.</summary>
    public bool IsPopupEnabled
    {
        get => (bool)GetValue(IsPopupEnabledProperty);
        set => SetValue(IsPopupEnabledProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (_popup is not null)
        {
            _popup.MouseLeave -= OnPopupMouseLeave;
        }

        _popup = GetTemplateChild(PopupPart) as Popup;

        if (_popup is not null)
        {
            _popup.MouseLeave += OnPopupMouseLeave;
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);

        _closeTimer.Stop();
        if (_popup is not null && IsPopupEnabled)
        {
            _popup.IsOpen = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);

        _closeTimer.Start();
    }

    private void OnPopupMouseLeave(object sender, MouseEventArgs e) => _closeTimer.Start();

    private void CloseUnlessHovered()
    {
        _closeTimer.Stop();

        if (_popup is not null && !IsMouseOver && _popup.Child?.IsMouseOver != true)
        {
            _popup.IsOpen = false;
        }
    }

    private static void OnIsPopupEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var hover = (HoverPopup)d;
        if (!(bool)e.NewValue && hover._popup is not null)
        {
            hover._popup.IsOpen = false;
        }
    }
}
