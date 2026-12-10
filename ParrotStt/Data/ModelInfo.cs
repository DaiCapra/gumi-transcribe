namespace ParrotStt.Data;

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
    int AccuracyScore = 0);
