using System.Diagnostics;
using System.Runtime.InteropServices;
using static GumikoTranscribe.Data.KeyboardInput;

namespace GumikoTranscribe.Data;

/// <summary>
/// Pastes through the clipboard and an injected Ctrl+V, which every kind of text box accepts. Typing each
/// character instead is slow for long text and garbled by some apps, such as terminals and remote desktops.
/// The text is kept out of clipboard history, and what was copied before is put back once it is pasted;
/// see <see cref="ClipboardOwner"/>.
/// </summary>
public sealed class TextPaster : ITextPaster, IDisposable
{
    /// <summary>How long to wait for the user to let go of Alt, Shift or Win, which would turn Ctrl+V into another shortcut.</summary>
    private static readonly TimeSpan _modifierTimeout = TimeSpan.FromSeconds(2);

    /// <summary>How long to wait for the target window to come to the front.</summary>
    private static readonly TimeSpan _activateTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>Time for a window that just came to the front to put the caret back in its text box.</summary>
    private static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// Longest wait for the target to read the text before switching back. Windows hands keys to whichever
    /// window is in front when it gets to them, so switching too soon would paste into the wrong one.
    /// </summary>
    private static readonly TimeSpan _readTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>Used instead when the read can't be seen, because a clipboard tool read the text first.</summary>
    private static readonly TimeSpan _pasteDelay = TimeSpan.FromMilliseconds(150);

    /// <summary>After the target has read the text, time for it to finish inserting it.</summary>
    private static readonly TimeSpan _insertDelay = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// How long the text stays on the clipboard after it was read, before what was copied before is put back.
    /// Some apps, such as ChatGPT's, read it and then drop the paste if the clipboard changes before they
    /// finish, which 10 ms isn't long enough for.
    /// </summary>
    private static readonly TimeSpan _restoreDelay = TimeSpan.FromMilliseconds(500);

    private readonly Lazy<ClipboardOwner> _clipboard = new(ClipboardOwner.Start);

    public PasteTarget CaptureTarget() => new(GetForegroundWindow());

    public void Paste(string text, PasteTarget? target = null)
    {
        var clipboard = _clipboard.Value;
        clipboard.Offer(text);
        WaitForModifiersReleased();

        var previous = target is { } t ? BringToFront(t.Window) : 0;
        var read = clipboard.NextRead();

        Press(VkControl, VkV);

        // Switch back the moment the target has the text, not before.
        var pasted = WaitForPaste(read);

        if (previous != 0)
        {
            BringToFront(previous);
        }

        // If the target never read it, it may still do so: leave the text for it.
        if (pasted)
        {
            Thread.Sleep(_restoreDelay);
            clipboard.Restore();
        }
    }

    /// <summary>False when the target didn't read the text in time.</summary>
    private static bool WaitForPaste(Task? read)
    {
        if (read is null)
        {
            Thread.Sleep(_pasteDelay);

            return true;
        }

        if (!read.Wait(_readTimeout))
        {
            return false;
        }

        Thread.Sleep(_insertDelay);

        return true;
    }

    public void Dispose()
    {
        if (_clipboard.IsValueCreated)
        {
            _clipboard.Value.Dispose();
        }
    }

    /// <summary>
    /// Activating a window puts the focus back on the control that last had it there, such as the text box
    /// being typed into. Returns the window that was in front before, or 0 when nothing was switched.
    /// </summary>
    private static nint BringToFront(nint window)
    {
        var previous = GetForegroundWindow();

        if (window == 0 || previous == window || !IsWindow(window) || IsIconic(window))
        {
            return 0;
        }

        // Windows only lets the app that sent the last input take over the foreground. Sending a key no app
        // uses makes that this one.
        Press(VkUnassigned);
        SetForegroundWindow(window);

        var started = Stopwatch.GetTimestamp();

        while (GetForegroundWindow() != window && Stopwatch.GetElapsedTime(started) < _activateTimeout)
        {
            Thread.Sleep(10);
        }

        Thread.Sleep(_settleDelay);

        return previous;
    }

    private static void WaitForModifiersReleased()
    {
        var started = Stopwatch.GetTimestamp();

        while (IsDown(VkShift) || IsDown(VkMenu) || IsDown(VkLWin) || IsDown(VkRWin))
        {
            if (Stopwatch.GetElapsedTime(started) > _modifierTimeout)
            {
                return;
            }

            Thread.Sleep(20);
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);
}
