namespace GumiTranscribe.Presentation.History;

/// <summary>One saved transcript in the history list.</summary>
public sealed record HistoryItemViewModel(string Id, string Text, string Details);
