using System.IO;

namespace GumikoTranscribe.Data;

public sealed class CorrectionsStore(AppPaths paths) : ICorrectionsStore
{
    private readonly object _lock = new();

    public IReadOnlyList<Correction> List()
    {
        lock (_lock)
        {
            try
            {
                return JsonFile.ReadOrSetAside<List<Correction>>(paths.CorrectionsFile, () => [], encrypted: true);
            }
            catch (IOException)
            {
                return [];
            }
        }
    }

    public void Save(IReadOnlyList<Correction> corrections)
    {
        lock (_lock)
        {
            JsonFile.Write(paths.CorrectionsFile, corrections, encrypted: true);
        }
    }
}
