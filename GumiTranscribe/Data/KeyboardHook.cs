using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GumiTranscribe.Data;

/// <summary>
/// A WH_KEYBOARD_LL hook. RegisterHotKey can't be used for hold-to-talk because it never reports the release.
/// Windows drops a low-level hook whose callback is slow, so the callback only flips a flag and posts the event.
/// </summary>
public sealed class KeyboardHook : IKeyboardHook, IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint LlkhfInjected = 0x10;

    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    /// <summary>An unassigned key code, sent so that letting go of Alt or Win alone doesn't open a menu or Start.</summary>
    private const ushort VkMask = 0xE8;

    private readonly LowLevelKeyboardProc _callback;
    private readonly object _lock = new();
    private SynchronizationContext? _context;
    private IntPtr _hook;
    private HotKey _combo = HotKey.Default;
    private bool _paused;
    private bool _held;

    public KeyboardHook()
    {
        // Kept in a field: a delegate passed to native code must outlive the hook.
        _callback = OnKey;
    }

    public event Action? Pressed;

    public event Action? Released;

    public void Install()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        _context = SynchronizationContext.Current;
        _hook = SetWindowsHookEx(WhKeyboardLl, _callback, GetModuleHandle(null), 0);

        if (_hook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not install the keyboard hook.");
        }
    }

    public void SetCombo(HotKey combo)
    {
        bool wasHeld;

        lock (_lock)
        {
            wasHeld = _held;
            _held = false;
            _combo = combo;
        }

        if (wasHeld)
        {
            Raise(Released);
        }
    }

    public void Pause()
    {
        bool wasHeld;

        lock (_lock)
        {
            wasHeld = _held;
            _held = false;
            _paused = true;
        }

        if (wasHeld)
        {
            Raise(Released);
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            _paused = false;
        }
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && Handle((int)message, Marshal.PtrToStructure<KbdLlHookStruct>(data)))
        {
            // Swallow the key so the focused app doesn't also get it.
            return 1;
        }

        return CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    private bool Handle(int message, KbdLlHookStruct key)
    {
        Action? raise = null;
        var swallow = false;
        var mask = false;

        lock (_lock)
        {
            // Injected keys include our own mask key and, later, the paste we send.
            if (_paused || (key.Flags & LlkhfInjected) != 0 || key.VkCode != _combo.VirtualKey)
            {
                return false;
            }

            var down = message is WmKeyDown or WmSysKeyDown;
            var up = message is WmKeyUp or WmSysKeyUp;

            if (down && _held)
            {
                // Auto-repeat while held. Swallowed even when not consuming, so holding "<" to talk types one "<", not a row.
                swallow = true;
            }
            else if (down && CurrentModifiers() == _combo.Modifiers)
            {
                _held = true;
                swallow = _combo.Consume;

                // Only needed when the app saw Alt or Win go down without the key that followed.
                mask = _combo.Consume && (_combo.Modifiers & (HotKeyModifiers.Alt | HotKeyModifiers.Win)) != 0;
                raise = Pressed;
            }
            else if (up && _held)
            {
                _held = false;
                swallow = _combo.Consume;
                raise = Released;
            }
        }

        if (mask)
        {
            SendMaskKey();
        }

        if (raise is not null)
        {
            Raise(raise);
        }

        return swallow;
    }

    private void Raise(Action? handler)
    {
        if (handler is null)
        {
            return;
        }

        if (_context is null)
        {
            ThreadPool.QueueUserWorkItem(_ => handler());
        }
        else
        {
            _context.Post(_ => handler(), null);
        }
    }

    private static HotKeyModifiers CurrentModifiers()
    {
        var modifiers = HotKeyModifiers.None;

        if (IsDown(VkControl))
        {
            modifiers |= HotKeyModifiers.Ctrl;
        }

        if (IsDown(VkMenu))
        {
            modifiers |= HotKeyModifiers.Alt;
        }

        if (IsDown(VkShift))
        {
            modifiers |= HotKeyModifiers.Shift;
        }

        if (IsDown(VkLWin) || IsDown(VkRWin))
        {
            modifiers |= HotKeyModifiers.Win;
        }

        return modifiers;
    }

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static void SendMaskKey()
    {
        var inputs = new[]
        {
            KeyInput(VkMask, keyUp: false),
            KeyInput(VkMask, keyUp: true),
        };

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
    }

    private static Input KeyInput(ushort virtualKey, bool keyUp) => new()
    {
        Type = 1, // INPUT_KEYBOARD
        Union = new InputUnion
        {
            Keyboard = new KeybdInput { VirtualKey = virtualKey, Flags = keyUp ? 0x0002u : 0u },
        },
    };

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public int VkCode;
        public int ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Union;
    }

    // The mouse member is never used, but it is the largest, so it sets the union's size to what SendInput expects.
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeybdInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeybdInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hookId, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
}
