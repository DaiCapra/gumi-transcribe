using System.Windows;
using System.Windows.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.HotKey;

public partial class HotKeyView
{
    private Window? _window;

    public HotKeyView()
    {
        InitializeComponent();
        Loaded += (_, _) => WatchWindowClicks();
        Unloaded += (_, _) => UnwatchWindowClicks();
    }

    private HotKeyViewModel ViewModel => (HotKeyViewModel)DataContext;

    private void OnShortcutClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        if (!ShortcutBox.IsKeyboardFocused)
        {
            ShortcutBox.Focusable = true;
            ShortcutBox.Focus();
        }
    }

    private void OnShortcutFocus(object sender, KeyboardFocusChangedEventArgs e) => ViewModel.BeginCapture();

    private void OnShortcutBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        ViewModel.EndCapture();
        ShortcutBox.Focusable = false;

        // Otherwise switching back to the window would hand focus straight back to the box.
        ForgetShortcutFocus();
    }

    // Clicking anywhere but the box (even empty space, which takes no focus) stops capturing.
    private void WatchWindowClicks()
    {
        _window = Window.GetWindow(this);

        if (_window is not null)
        {
            _window.PreviewMouseDown += OnWindowMouseDown;
        }
    }

    private void UnwatchWindowClicks()
    {
        if (_window is not null)
        {
            _window.PreviewMouseDown -= OnWindowMouseDown;
            _window = null;
        }
    }

    private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ShortcutBox.IsKeyboardFocusWithin
            && !(e.OriginalSource is DependencyObject source && ShortcutBox.IsAncestorOf(source)))
        {
            Keyboard.ClearFocus();
        }
    }

    private void ForgetShortcutFocus()
    {
        var scope = FocusManager.GetFocusScope(ShortcutBox);

        if (scope is not null && FocusManager.GetFocusedElement(scope) == ShortcutBox)
        {
            FocusManager.SetFocusedElement(scope, null);
        }
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnShortcutKeyDown(object sender, KeyEventArgs e)
    {
        // Alt combinations arrive as Key.System, with the real key in SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = CurrentModifiers();

        // Plain Tab still moves focus, so the box can't trap the keyboard.
        if (key == Key.Tab && modifiers == ShortcutModifiers.None)
        {
            return;
        }

        // Handled before the await, so the key never reaches the box or the window.
        e.Handled = true;

        // Holding a key would otherwise save it again on every repeat.
        if (e.IsRepeat)
        {
            return;
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);

        if (await ViewModel.CaptureAsync(modifiers, Shortcut.IsModifierKey(virtualKey) ? null : virtualKey))
        {
            Keyboard.ClearFocus();
        }
    }

    // Swallowed so letting go of Alt doesn't move focus to the window menu.
    private void OnShortcutKeyUp(object sender, KeyEventArgs e) => e.Handled = true;

    private static ShortcutModifiers CurrentModifiers()
    {
        var modifiers = ShortcutModifiers.None;
        var keyboard = Keyboard.Modifiers;

        if (keyboard.HasFlag(ModifierKeys.Control))
        {
            modifiers |= ShortcutModifiers.Ctrl;
        }

        if (keyboard.HasFlag(ModifierKeys.Alt))
        {
            modifiers |= ShortcutModifiers.Alt;
        }

        if (keyboard.HasFlag(ModifierKeys.Shift))
        {
            modifiers |= ShortcutModifiers.Shift;
        }

        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
        {
            modifiers |= ShortcutModifiers.Win;
        }

        return modifiers;
    }
}
