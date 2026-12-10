namespace GumikoTranscribe.Data;

/// <summary>Owns the model files on disk. A download in progress lives in a ".partial" file next to the final one.</summary>
public interface IModelStore
{
    /// <summary>True when the finished model file exists.</summary>
    bool IsDownloaded(ModelInfo model);

    /// <summary>Size in bytes of the partial file, or 0 when there is none.</summary>
    long GetPartialSize(ModelInfo model);

    /// <summary>Full path of the finished model file, whether or not it exists.</summary>
    string GetPath(ModelInfo model);

    /// <summary>Full path of the partial file. Makes sure the models folder exists.</summary>
    string GetPartialPath(ModelInfo model);

    /// <summary>Renames the partial file to the finished file, replacing any old one.</summary>
    void Promote(ModelInfo model);

    /// <summary>Deletes only the partial file, if any.</summary>
    void DeletePartial(ModelInfo model);

    /// <summary>Deletes the finished file and the partial file, if any.</summary>
    void Delete(ModelInfo model);
}
