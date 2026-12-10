using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// Shows <see cref="PopupContent"/> below its content while the mouse is over it. Unlike a tooltip,
/// the popup stays open while the mouse is over the popup too, so it can hold a list to scroll, and while
/// something in it has the keyboard, so it can hold a box to type in.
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

    // The window whose clicks close the popup while it is open.
    private Window? _window;

    static HoverPopup()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(HoverPopup), new FrameworkPropertyMetadata(typeof(HoverPopup)));
    }

    /// <summary>Raised when the popup closes, so what was typed in it can be cleared.</summary>
    public event EventHandler? PopupClosed;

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
            _popup.LostKeyboardFocus -= OnPopupLostKeyboardFocus;
            _popup.MouseDown -= OnPopupMouseDown;
            _popup.Opened -= OnPopupOpened;
            _popup.Closed -= OnPopupClosed;
        }

        _popup = GetTemplateChild(PopupPart) as Popup;

        if (_popup is not null)
        {
            _popup.MouseLeave += OnPopupMouseLeave;
            _popup.LostKeyboardFocus += OnPopupLostKeyboardFocus;
            _popup.MouseDown += OnPopupMouseDown;
            _popup.Opened += OnPopupOpened;
            _popup.Closed += OnPopupClosed;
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

    private void OnPopupLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => _closeTimer.Start();

    // Clicks in the popup bubble up to the elements around this one; stop them so they don't click those too.
    private static void OnPopupMouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    // While open, a click elsewhere in the window or switching away closes it, even when it has the keyboard.
    private void OnPopupOpened(object? sender, EventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window is not null)
        {
            _window.PreviewMouseDown += OnWindowPreviewMouseDown;
            _window.Deactivated += OnWindowDeactivated;
        }
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        if (_window is not null)
        {
            _window.PreviewMouseDown -= OnWindowPreviewMouseDown;
            _window.Deactivated -= OnWindowDeactivated;
            _window = null;
        }

        // Don't leave the keyboard in a box nobody can see.
        if (_popup?.Child?.IsKeyboardFocusWithin == true)
        {
            Keyboard.ClearFocus();
        }

        PopupClosed?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsMouseOver && _popup?.Child?.IsMouseOver != true)
        {
            Close();
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => Close();

    private void Close()
    {
        _closeTimer.Stop();
        if (_popup is not null)
        {
            _popup.IsOpen = false;
        }
    }

    private void CloseUnlessHovered()
    {
        _closeTimer.Stop();

        if (!IsMouseOver && _popup?.Child?.IsMouseOver != true && _popup?.Child?.IsKeyboardFocusWithin != true)
        {
            Close();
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
