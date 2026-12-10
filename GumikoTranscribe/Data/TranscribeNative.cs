using System.Runtime.InteropServices;
using System.Text;

namespace GumikoTranscribe.Data;

/// <summary>
/// The parts of transcribe.cpp's C API (<c>include/transcribe.h</c>, v0.6.0) that the app uses. Structs mirror the
/// header field by field; <see cref="CheckAbi"/> compares their sizes with the library's before anything else runs.
/// C <c>bool</c> fields are bytes, so every struct stays blittable.
/// </summary>
internal static unsafe partial class TranscribeNative
{
    public const string Version = "0.6.0";

    private const string Library = "transcribe";

    /// <summary>Optional abilities a model may have; only those the app uses.</summary>
    public enum Feature
    {
        Vocabulary = 7,
    }

    public enum Status
    {
        Ok = 0,
        InvalidArg = 1,
        FileNotFound = 3,
        Backend = 8,
        UnsupportedLanguage = 10,
        BadStructSize = 14,
        InputTooShort = 21,
    }

    public enum BackendRequest
    {
        Auto = 0,
        Cpu = 1,
        Vulkan = 3,
    }

    public enum DeviceType
    {
        Cpu = 0,
        Gpu = 1,
        IntegratedGpu = 2,
        Accelerator = 3,
    }

    public enum LogLevel
    {
        None = 0,
        Info = 1,
        Warn = 2,
        Error = 3,
        Debug = 4,
        Continue = 5,
    }

    public const uint BackendMaskCpu = 0x1;
    public const uint BackendMaskVulkan = 0x4;

    private enum AbiStruct
    {
        ModelLoadParams = 0,
        SessionParams = 1,
        RunParams = 2,
        Segment = 6,
        DeviceInfo = 13,
        BackendInitParams = 15,
        VadInfo = 24,
        VadResult = 27,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BackendInitParams
    {
        public ulong StructSize;
        public byte* ArtifactDir;
        public uint AllowedBackends;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ModelLoadParams
    {
        public ulong StructSize;
        public BackendRequest Backend;
        public nint Device;
        public byte NoMmap;
        public byte MetadataOnly;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SessionParams
    {
        public ulong StructSize;
        public int Threads;
        public int KvType;
        public int ContextTokens;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RunParams
    {
        public ulong StructSize;
        public int Task;
        public int Timestamps;
        public int Pnc;
        public int Itn;
        public int Diarize;
        public byte* Language;
        public byte* TargetLanguage;
        public byte KeepSpecialTags;
        public nint Family;
        public int SpecKDrafts;
        public byte** Vocabulary;
        public int VocabularyCount;
        public byte* Prompt;
        public byte* Prefix;
        public int TranscriptStyle;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Segment
    {
        public ulong StructSize;
        public long StartMs;
        public long EndMs;
        public int FirstWord;
        public int WordCount;
        public int FirstToken;
        public int TokenCount;
        public byte* Text;
        public int SpeakerId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DeviceInfo
    {
        public ulong StructSize;
        public byte* Name;
        public byte* Description;
        public byte* Kind;
        public byte* DeviceId;
        public ulong MemoryTotal;
        public ulong MemoryFree;
        public DeviceType Type;
        public byte* DeviceUuid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct VadInfo
    {
        public ulong StructSize;
        public int SampleRate;
        public int FrameSamples;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct VadResult
    {
        public ulong StructSize;
        public int ProbCount;
        public long FirstFrame;
        public int SegmentCount;
    }

    [LibraryImport(Library, EntryPoint = "transcribe_version")]
    private static partial byte* VersionNative();

    [LibraryImport(Library, EntryPoint = "transcribe_status_string")]
    private static partial byte* StatusStringNative(int status);

    [LibraryImport(Library, EntryPoint = "transcribe_abi_struct_size")]
    private static partial nuint AbiStructSize(AbiStruct which);

    [LibraryImport(Library, EntryPoint = "transcribe_log_set")]
    public static partial void LogSet(delegate* unmanaged[Cdecl]<LogLevel, byte*, void*, void> callback, void* userData);

    [LibraryImport(Library, EntryPoint = "transcribe_backend_init_params_init")]
    public static partial void BackendInitParamsInit(BackendInitParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_init_backends_ex")]
    public static partial Status InitBackendsEx(BackendInitParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_allowed_backends")]
    public static partial uint AllowedBackends();

    [LibraryImport(Library, EntryPoint = "transcribe_backend_available")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool BackendAvailable(BackendRequest kind);

    [LibraryImport(Library, EntryPoint = "transcribe_device_info_init")]
    public static partial void DeviceInfoInit(DeviceInfo* p);

    [LibraryImport(Library, EntryPoint = "transcribe_device_get_info")]
    public static partial Status DeviceGetInfo(nint device, DeviceInfo* info);

    [LibraryImport(Library, EntryPoint = "transcribe_model_load_params_init")]
    public static partial void ModelLoadParamsInit(ModelLoadParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_session_params_init")]
    public static partial void SessionParamsInit(SessionParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_run_params_init")]
    public static partial void RunParamsInit(RunParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_open")]
    private static partial Status Open(byte* path, ModelLoadParams* load, SessionParams* session, nint* outSession);

    [LibraryImport(Library, EntryPoint = "transcribe_model_load_file")]
    private static partial Status ModelLoadFile(byte* path, ModelLoadParams* load, nint* outModel);

    [LibraryImport(Library, EntryPoint = "transcribe_model_free")]
    public static partial void ModelFree(nint model);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_info_init")]
    public static partial void VadInfoInit(VadInfo* p);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_get_info")]
    public static partial Status VadGetInfo(nint model, VadInfo* info);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_session_init")]
    public static partial Status VadSessionInit(nint model, void* sessionParams, nint* outSession);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_session_free")]
    public static partial void VadSessionFree(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_stream_feed")]
    public static partial Status VadStreamFeed(nint session, float* pcm, int sampleCount);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_stream_flush")]
    public static partial Status VadStreamFlush(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_result_init")]
    public static partial void VadResultInit(VadResult* p);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_get_result")]
    public static partial Status VadGetResult(nint session, VadResult* result);

    [LibraryImport(Library, EntryPoint = "transcribe_vad_probs")]
    public static partial float* VadProbs(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_session_free")]
    public static partial void SessionFree(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_get_model")]
    public static partial nint GetModel(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_model_supports")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool ModelSupports(nint model, Feature feature);

    [LibraryImport(Library, EntryPoint = "transcribe_model_device")]
    public static partial nint ModelDevice(nint model);

    [LibraryImport(Library, EntryPoint = "transcribe_run")]
    public static partial Status Run(nint session, float* pcm, int sampleCount, RunParams* p);

    [LibraryImport(Library, EntryPoint = "transcribe_n_segments")]
    public static partial int SegmentCount(nint session);

    [LibraryImport(Library, EntryPoint = "transcribe_segment_init")]
    public static partial void SegmentInit(Segment* p);

    [LibraryImport(Library, EntryPoint = "transcribe_get_segment")]
    public static partial Status GetSegment(nint session, int index, Segment* segment);

    [LibraryImport(Library, EntryPoint = "transcribe_full_text")]
    private static partial byte* FullTextNative(nint session);

    public static string LibraryVersion() => Utf8(VersionNative()) ?? "";

    public static string StatusString(Status status) => Utf8(StatusStringNative((int)status)) ?? status.ToString();

    /// <summary>Copies the session's text, which the library may replace on the next call.</summary>
    public static string FullText(nint session) => Utf8(FullTextNative(session)) ?? "";

    /// <summary>Throws when the library is not the version these structs were written for.</summary>
    public static void CheckAbi()
    {
        var version = LibraryVersion();

        if (version != Version)
        {
            throw new InvalidOperationException($"transcribe.cpp is version {version}; the app needs {Version}.");
        }

        Check<BackendInitParams>(AbiStruct.BackendInitParams);
        Check<ModelLoadParams>(AbiStruct.ModelLoadParams);
        Check<SessionParams>(AbiStruct.SessionParams);
        Check<RunParams>(AbiStruct.RunParams);
        Check<Segment>(AbiStruct.Segment);
        Check<DeviceInfo>(AbiStruct.DeviceInfo);
        Check<VadInfo>(AbiStruct.VadInfo);
        Check<VadResult>(AbiStruct.VadResult);
    }

    public static string? Utf8(byte* text) => text is null ? null : Marshal.PtrToStringUTF8((nint)text);

    public static Status Open(string path, ModelLoadParams* load, SessionParams* session, nint* outSession)
    {
        fixed (byte* pathPointer = NullTerminatedUtf8(path))
        {
            return Open(pathPointer, load, session, outSession);
        }
    }

    public static Status ModelLoadFile(string path, ModelLoadParams* load, nint* outModel)
    {
        fixed (byte* pathPointer = NullTerminatedUtf8(path))
        {
            return ModelLoadFile(pathPointer, load, outModel);
        }
    }

    /// <summary>The text as a C string, for pinning and passing to the library; null stays null.</summary>
    public static byte[]? NullTerminatedUtf8(string? text) => text is null ? null : Encoding.UTF8.GetBytes(text + "\0");

    private static void Check<T>(AbiStruct which) where T : unmanaged
    {
        var expected = AbiStructSize(which);

        if (expected != (nuint)sizeof(T))
        {
            throw new InvalidOperationException(
                $"transcribe.cpp's {which} is {expected} bytes; the app's is {sizeof(T)}.");
        }
    }
}
