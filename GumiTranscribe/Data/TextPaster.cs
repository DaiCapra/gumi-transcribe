using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace GumiTranscribe.Data;

/// <summary>
/// Pastes through the clipboard and an injected Ctrl+V, which every kind of text box accepts. Typing each
/// character instead is slow for long text and garbled by some apps, such as terminals and remote desktops.
/// </summary>
public sealed class TextPaster : ITextPaster
{
    /// <summary>How long to wait for the user to let go of Alt, Shift or Win, which would turn Ctrl+V into another shortcut.</summary>
    private static readonly TimeSpan _modifierTimeout = TimeSpan.FromSeconds(2);

    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;
    private const int VkShift = 0x10;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const uint KeyEventFKeyUp = 0x0002;

    public void Paste(string text)
    {
        SetClipboard(text);
        WaitForModifiersReleased();
        SendCtrlV();
    }

    /// <summary>The clipboard needs an STA thread, and the caller is on a pool thread.</summary>
    private static void SetClipboard(string text)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                // Copy, so the text stays on the clipboard after this thread ends. WPF retries while another app holds it.
                Clipboard.SetDataObject(PrivateText(text), copy: true);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
        {
            throw error;
        }
    }

    /// <summary>
    /// The text, marked so Windows keeps it out of clipboard history (Win+V) and doesn't sync it to other
    /// devices. The last marker asks clipboard managers to ignore it too. It still pastes everywhere as usual.
    /// </summary>
    private static DataObject PrivateText(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        data.SetData("CanIncludeInClipboardHistory", Dword(0));
        data.SetData("CanUploadToCloudClipboard", Dword(0));
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", Dword(0));

        return data;
    }

    // A stream is written to the clipboard as raw bytes, which is how these markers are read.
    private static MemoryStream Dword(int value) => new(BitConverter.GetBytes(value));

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

    private static void SendCtrlV()
    {
        var inputs = new[]
        {
            KeyInput(VkControl, keyUp: false),
            KeyInput(VkV, keyUp: false),
            KeyInput(VkV, keyUp: true),
            KeyInput(VkControl, keyUp: true),
        };

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
    }

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static Input KeyInput(ushort virtualKey, bool keyUp) => new()
    {
        Type = 1, // INPUT_KEYBOARD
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
