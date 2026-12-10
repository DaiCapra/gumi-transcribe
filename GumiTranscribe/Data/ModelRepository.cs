namespace GumiTranscribe.Data;

/// <summary>
/// The Hugging Face repositories model files come from. URLs name a commit, not a branch, so a later upload
/// can't change a file under us; the SHA-256 check would reject it anyway.
/// </summary>
public static class ModelRepository
{
    public const string WhisperCpp = "ggerganov/whisper.cpp";
    public const string WhisperCppRevision = "5359861c739e955e79d9a303bcbc70fb988958b1";

    public const string CohereTranscribe = "handy-computer/cohere-transcribe-03-2026-gguf";
    public const string CohereTranscribeRevision = "dfa4adebb64f3076b7b6b90b721275cc069cb421";

    public const string CohereTranscribe2Nano = "handy-computer/cohere-transcribe-2.0-nano-gguf";
    public const string CohereTranscribe2NanoRevision = "e964315c3683c5c767418452ccce0819f455ac11";

    public const string ParakeetUnifiedEn = "handy-computer/parakeet-unified-en-0.6b-gguf";
    public const string ParakeetUnifiedEnRevision = "7e948f21b7bdbac698d3318db9d350f1096f3b6c";

    public const string ParakeetTdtV3 = "handy-computer/parakeet-tdt-0.6b-v3-gguf";
    public const string ParakeetTdtV3Revision = "85ac09ea12fc4b1112fa76810059364bc6adc9de";

    public const string ParakeetUltra = "handy-computer/parakeet-ultra-gguf";
    public const string ParakeetUltraRevision = "39eeb55181f0d354fd934f06e92fd8d5037fed8e";

    public const string ParakeetTdtCtc110M = "handy-computer/parakeet-tdt_ctc-110m-gguf";
    public const string ParakeetTdtCtc110MRevision = "9d66d34f9e1594075c5dd72c90c0f4c321b29f21";

    public const string Canary180MFlash = "handy-computer/canary-180m-flash-gguf";
    public const string Canary180MFlashRevision = "46b86384d1db59108d6e060a0fc00924cb58499f";

    public const string Qwen3Asr17B = "handy-computer/Qwen3-ASR-1.7B-gguf";
    public const string Qwen3Asr17BRevision = "92282af1610a2db19d66f2bef1e260f5deca782d";

    public static Uri FileUrl(string repository, string revision, string fileName) =>
        new($"https://huggingface.co/{repository}/resolve/{revision}/{fileName}");
}
