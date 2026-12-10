namespace GumikoTranscribe.Presentation.History;

/// <summary>One saved transcript in the history list.</summary>
/// <param name="IsNew">Saved since the list was last shown, rather than there from the start.</param>
public sealed record HistoryItemViewModel(string Id, string Text, string Details, bool IsNew = false);
