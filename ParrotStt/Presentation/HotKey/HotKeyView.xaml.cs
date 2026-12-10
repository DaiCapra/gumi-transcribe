using System.Windows.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.HotKey;

public partial class HotKeyView
{
    public HotKeyView()
    {
        InitializeComponent();
    }

    private HotKeyViewModel ViewModel => (HotKeyViewModel)DataContext;

    private void OnShortcutFocus(object sender, KeyboardFocusChangedEventArgs e) => ViewModel.BeginCapture();

    private void OnShortcutBlur(object sender, KeyboardFocusChangedEventArgs e) => ViewModel.EndCapture();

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
        await ViewModel.CaptureAsync(modifiers, Shortcut.IsModifierKey(virtualKey) ? null : virtualKey);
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
