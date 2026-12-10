using System.Runtime.InteropServices;

namespace GumikoTranscribe.Data;

/// <summary>
/// The app works while another window is in front, and Windows 11 runs background processes slower to save power
/// (EcoQoS): lower clock speeds, and only the efficiency cores on hybrid CPUs. That made transcribing slower.
/// </summary>
public static partial class PowerThrottling
{
    private const int ProcessPowerThrottling = 4;
    private const uint CurrentVersion = 1;
    private const uint ExecutionSpeed = 0x1;

    /// <summary>Asks Windows to run the app at full speed even in the background. Returns false where it isn't supported.</summary>
    public static unsafe bool Disable()
    {
        // Controlling execution speed with its state bit off means "never throttle".
        var state = new State { Version = CurrentVersion, ControlMask = ExecutionSpeed, StateMask = 0 };

        return SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, &state, (uint)sizeof(State));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SetProcessInformation(nint process, int informationClass, void* information, uint size);
}
