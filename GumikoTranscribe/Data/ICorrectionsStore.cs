namespace GumikoTranscribe.Data;

/// <summary>A sentence the model got wrong, and what was said.</summary>
/// <param name="Wrote">The transcript as the model wrote it.</param>
/// <param name="Meant">The sentence as it should have been.</param>
public sealed record Correction(string Wrote, string Meant);

/// <summary>
/// The user's corrected sentences, kept in corrections.dat in the data folder and encrypted for the current Windows
/// user, since they hold what the user said. Safe to call from any thread.
/// </summary>
public interface ICorrectionsStore
{
    /// <summary>The corrections, newest first, or none when the file is missing or unreadable.</summary>
    IReadOnlyList<Correction> List();

    /// <summary>Replaces every correction with these.</summary>
    /// <exception cref="System.IO.IOException">The file stayed locked; nothing was saved.</exception>
    void Save(IReadOnlyList<Correction> corrections);
}
