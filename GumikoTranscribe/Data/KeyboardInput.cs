using System.Runtime.InteropServices;

namespace GumikoTranscribe.Data;

/// <summary>Reads and injects key presses, for <see cref="KeyboardHook"/> and <see cref="TextPaster"/>.</summary>
internal static class KeyboardInput
{
    public const ushort VkEscape = 0x1B;
    public const ushort VkShift = 0x10;
    public const ushort VkControl = 0x11;
    public const ushort VkMenu = 0x12;
    public const ushort VkV = 0x56;
    public const ushort VkLWin = 0x5B;
    public const ushort VkRWin = 0x5C;

    /// <summary>Unassigned, so no app reacts to it.</summary>
    public const ushort VkUnassigned = 0xE8;

    private const uint InputKeyboard = 1;
    private const uint KeyEventFKeyUp = 0x0002;

    public static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    /// <summary>Presses the keys in order, then lets them go in reverse, so <c>Press(VkControl, VkV)</c> is Ctrl+V.</summary>
    public static void Press(params ushort[] keys)
    {
        var inputs = new Input[keys.Length * 2];

        for (var i = 0; i < keys.Length; i++)
        {
            inputs[i] = KeyInput(keys[i], keyUp: false);
            inputs[^(i + 1)] = KeyInput(keys[i], keyUp: true);
        }

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
    }

    private static Input KeyInput(ushort virtualKey, bool keyUp) => new()
    {
        Type = InputKeyboard,
        Union = new InputUnion
        {
            Keyboard = new KeybdInput { VirtualKey = virtualKey, Flags = keyUp ? KeyEventFKeyUp : 0u },
        },
    };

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

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}
