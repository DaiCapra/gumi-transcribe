namespace GumikoTranscribe.Controllers;

public sealed record SavedTranscript(string Id, Transcript Transcript);

/// <param name="Enabled">Whether new transcripts are saved.</param>
/// <param name="Limit">How many transcripts are kept; 0 keeps them all.</param>
/// <param name="Items">The saved transcripts, newest first.</param>
public sealed record HistoryState(bool Enabled, int Limit, IReadOnlyList<SavedTranscript> Items);

/// <summary>Saves each transcript to the data folder while history is turned on.</summary>
public interface IHistoryController
{
    /// <summary>The setting or the saved transcripts changed. May be raised on any thread.</summary>
    event Action? Changed;

    Task<HistoryState> GetAsync();

    /// <summary>Turning history off stops saving; transcripts already saved are kept until cleared.</summary>
    Task SetEnabledAsync(bool enabled);

    /// <summary>Takes effect when the next transcript is saved, so lowering it drops nothing at once. Below 0 counts as 0.</summary>
    Task SetLimitAsync(int limit);

    Task DeleteAsync(string id);

    /// <summary>Deletes every saved transcript.</summary>
    Task ClearAsync();
}
