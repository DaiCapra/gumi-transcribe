namespace GumikoTranscribe.Presentation.History;

/// <summary>One choice in the history size list. A value of 0 keeps every transcript.</summary>
public sealed record HistoryLimitOption(int Value, string Name);
