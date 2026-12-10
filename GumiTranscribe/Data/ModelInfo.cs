namespace GumiTranscribe.Data;

/// <summary>One downloadable speech model.</summary>
/// <param name="SpeedScore">Rough transcription speed, 0 to 100, higher is faster.</param>
/// <param name="AccuracyScore">Rough English accuracy, 0 to 100, higher is more accurate.</param>
public sealed record ModelInfo(
    string Id,
    string Name,
    string Description,
    string FileName,
    Uri Url,
    long SizeBytes,
    string Sha256,
    int SpeedScore = 0,
    int AccuracyScore = 0)
{
    /// <summary>Codes of the languages it transcribes, such as "en". transcribe.cpp rejects any other.</summary>
    public IReadOnlyList<string> Languages { get; init; } = ["en"];

    /// <summary>True when it can tell the language itself; otherwise it must be told.</summary>
    public bool DetectsLanguage { get; init; }

    /// <summary>How many languages it transcribes; 1 means English only.</summary>
    public int LanguageCount => Languages.Count;
}
