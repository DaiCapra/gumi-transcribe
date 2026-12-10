using System.IO;

namespace GumiTranscribe.Data;

public sealed class ModelStore(AppPaths paths) : IModelStore
{
    private readonly AppPaths _paths = paths;

    public bool IsDownloaded(ModelInfo model) => File.Exists(GetPath(model));

    public long GetPartialSize(ModelInfo model)
    {
        var partial = new FileInfo(PartialPath(model));

        return partial.Exists ? partial.Length : 0;
    }

    public string GetPath(ModelInfo model) => Path.Combine(_paths.ModelsFolder, model.FileName);

    public string GetPartialPath(ModelInfo model)
    {
        Directory.CreateDirectory(_paths.ModelsFolder);

        return PartialPath(model);
    }

    public void Promote(ModelInfo model) => File.Move(PartialPath(model), GetPath(model), overwrite: true);

    public void DeletePartial(ModelInfo model) => DeleteIfExists(PartialPath(model));

    public void Delete(ModelInfo model)
    {
        DeleteIfExists(GetPath(model));
        DeleteIfExists(PartialPath(model));
    }

    private string PartialPath(ModelInfo model) => GetPath(model) + ".partial";

    private static void DeleteIfExists(string path)
    {
        // File.Delete ignores a missing file but throws when its folder is missing.
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
