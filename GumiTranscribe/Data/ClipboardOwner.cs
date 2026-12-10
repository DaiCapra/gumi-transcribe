using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GumiTranscribe.Data;

/// <summary>
/// Owns the clipboard from a thread of its own and hands the text over only when an app asks for it
/// ("delayed rendering"). That request tells us the paste has arrived, so the switch back to the user's
/// window can happen at once instead of after a guessed delay. Once pasted, what the user had copied
/// before is put back.
/// </summary>
internal sealed class ClipboardOwner : IDisposable
{
    private const int WmRenderFormat = 0x0305;
    private const int WmRenderAllFormats = 0x0306;
    private const int WmDestroyClipboard = 0x0307;
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;
    private const int OpenAttempts = 10;
    private static readonly IntPtr HwndMessage = new(-3);

    // Formats whose data is a GDI object rather than memory, so it can't be copied. Windows makes CF_BITMAP
    // from CF_DIB again, so images still come back.
    private static readonly HashSet<uint> _handleFormats = [2, 3, 9, 14, 0x80, 0x82, 0x83, 0x8E];
    private const uint GdiObjectFirst = 0x0300;
    private const uint GdiObjectLast = 0x03FF;

    // Markers that keep the text out of clipboard history (Win+V), off other devices, and out of clipboard managers.
    private static readonly string[] _privateFormats =
        ["CanIncludeInClipboardHistory", "CanUploadToCloudClipboard", "ExcludeClipboardContentFromMonitorProcessing"];

    private readonly Dispatcher _dispatcher;
    private readonly HwndSource _window;

    // Only touched on the owner's thread.
    private string? _text;
    private bool _rendered;
    private TaskCompletionSource? _read;
    private List<(uint Format, byte[] Bytes)> _saved = [];

    private ClipboardOwner()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _window = new HwndSource(new HwndSourceParameters("Gumi Transcribe clipboard")
        {
            ParentWindow = HwndMessage,
            WindowStyle = 0,
        });
        _window.AddHook(WndProc);
    }

    /// <summary>Starts the thread that owns the clipboard. It runs until <see cref="Dispose"/>.</summary>
    public static ClipboardOwner Start()
    {
        ClipboardOwner? owner = null;
        Exception? error = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            try
            {
                owner = new ClipboardOwner();
            }
            catch (Exception ex)
            {
                error = ex;
            }

            ready.Set();

            if (owner is not null)
            {
                Dispatcher.Run();
            }
        })
        {
            IsBackground = true,
            Name = "Clipboard owner",
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();

        return owner ?? throw error!;
    }

    /// <summary>Puts the text on the clipboard. Apps get it as usual; it is handed over when the first one reads it.</summary>
    /// <exception cref="Win32Exception">Another app kept the clipboard locked.</exception>
    public void Offer(string text) => _dispatcher.Invoke(() =>
    {
        if (!TryOpen())
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Another app is holding the clipboard.");
        }

        try
        {
            // While an earlier transcript is still there, what was saved before it is still what to put back.
            if (_text is null)
            {
                _saved = Save();
            }

            EmptyClipboard();
            _text = text;
            _rendered = false;
            _read = null;

            // Null data: Windows asks for it with WM_RENDERFORMAT when an app reads it.
            SetClipboardData(CfUnicodeText, IntPtr.Zero);
            MarkPrivate(except: []);
        }
        finally
        {
            CloseClipboard();
        }
    });

    /// <summary>
    /// Puts back what was on the clipboard before <see cref="Offer"/>. Does nothing when another app has
    /// replaced the text since, or when the clipboard was empty.
    /// </summary>
    public void Restore() => _dispatcher.Invoke(() =>
    {
        if (_text is null || _saved.Count == 0 || !TryOpen())
        {
            return;
        }

        try
        {
            EmptyClipboard();
            _text = null;

            foreach (var (format, bytes) in _saved)
            {
                SetGlobal(format, bytes);
            }

            // It is already in clipboard history from when the user copied it, so keep it from going in twice.
            MarkPrivate(except: _saved);
        }
        finally
        {
            CloseClipboard();
        }
    });

    /// <summary>
    /// Completes when an app next reads the text. Null when one already has, such as a clipboard tool that
    /// read it the moment it was offered; then a later read can't be seen.
    /// </summary>
    public Task? NextRead() => _dispatcher.Invoke(() =>
    {
        if (_rendered || _text is null)
        {
            return null;
        }

        _read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        return _read.Task;
    });

    /// <summary>Leaves the text on the clipboard and ends the thread.</summary>
    public void Dispose()
    {
        _dispatcher.Invoke(() =>
        {
            // Destroying the owner window asks it to render, so the text stays on the clipboard after the app exits.
            _window.Dispose();
            _dispatcher.InvokeShutdown();
        });
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            // An app is reading it, with the clipboard already open.
            case WmRenderFormat when (uint)wParam == CfUnicodeText && _text is not null:
                Render();
                _read?.TrySetResult();
                handled = true;
                break;

            // The window is going away while it still owns the clipboard.
            case WmRenderAllFormats when !_rendered && _text is not null:
                if (OpenClipboard(hwnd))
                {
                    if (GetClipboardOwner() == hwnd)
                    {
                        Render();
                    }

                    CloseClipboard();
                }

                handled = true;
                break;

            // Another app replaced the clipboard.
            case WmDestroyClipboard:
                _text = null;
                _read?.TrySetResult();
                break;
        }

        return IntPtr.Zero;
    }

    private void Render()
    {
        var bytes = new byte[(_text!.Length + 1) * 2];
        System.Text.Encoding.Unicode.GetBytes(_text, 0, _text.Length, bytes, 0);
        SetGlobal(CfUnicodeText, bytes);
        _rendered = true;
    }

    /// <summary>Another app may have the clipboard open for a moment, so this retries briefly.</summary>
    private bool TryOpen()
    {
        for (var attempt = 1; ; attempt++)
        {
            if (OpenClipboard(_window.Handle))
            {
                return true;
            }

            if (attempt == OpenAttempts)
            {
                return false;
            }

            Thread.Sleep(20);
        }
    }

    /// <summary>Copies every format on the open clipboard that is held in memory.</summary>
    private static List<(uint Format, byte[] Bytes)> Save()
    {
        var saved = new List<(uint Format, byte[] Bytes)>();

        for (var format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
        {
            if (_handleFormats.Contains(format) || format is >= GdiObjectFirst and <= GdiObjectLast)
            {
                continue;
            }

            var memory = GetClipboardData(format);
            var size = memory == IntPtr.Zero ? 0 : (int)GlobalSize(memory);
            var source = size == 0 ? IntPtr.Zero : GlobalLock(memory);

            if (source == IntPtr.Zero)
            {
                continue;
            }

            var bytes = new byte[size];
            Marshal.Copy(source, bytes, 0, size);
            GlobalUnlock(memory);
            saved.Add((format, bytes));
        }

        return saved;
    }

    /// <summary>Adds the <see cref="_privateFormats"/> markers to the open clipboard, but none already in <paramref name="except"/>.</summary>
    private static void MarkPrivate(List<(uint Format, byte[] Bytes)> except)
    {
        foreach (var format in _privateFormats)
        {
            var id = RegisterClipboardFormat(format);

            if (!except.Exists(saved => saved.Format == id))
            {
                SetGlobal(id, BitConverter.GetBytes(0));
            }
        }
    }

    // The clipboard takes ownership of the memory when this succeeds.
    private static void SetGlobal(uint format, byte[] bytes)
    {
        var memory = GlobalAlloc(GmemMoveable, (nuint)bytes.Length);

        if (memory == IntPtr.Zero)
        {
            return;
        }

        Marshal.Copy(bytes, 0, GlobalLock(memory), bytes.Length);
        GlobalUnlock(memory);

        if (SetClipboardData(format, memory) == IntPtr.Zero)
        {
            GlobalFree(memory);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr owner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint format, IntPtr memory);

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardOwner();

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardData(uint format);

    [DllImport("user32.dll")]
    private static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string name);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr memory);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr memory);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr memory);

    [DllImport("kernel32.dll")]
    private static extern nuint GlobalSize(IntPtr memory);
}
