namespace ParrotStt.Data;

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

    public static Uri FileUrl(string repository, string revision, string fileName) =>
        new($"https://huggingface.co/{repository}/resolve/{revision}/{fileName}");
}
