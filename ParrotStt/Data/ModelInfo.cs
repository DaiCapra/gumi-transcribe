namespace ParrotStt.Data;

/// <summary>One downloadable speech model.</summary>
public sealed record ModelInfo(
    string Id,
    string Name,
    string Description,
    string FileName,
    Uri Url,
    long SizeBytes,
    string Sha256);
