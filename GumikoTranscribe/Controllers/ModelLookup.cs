using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>Finding catalog models by id, shared by the controllers.</summary>
internal static class ModelLookup
{
    /// <summary>The catalog model with this id, or null when there is none.</summary>
    public static ModelInfo? Find(this IModelCatalog catalog, string? id) =>
        catalog.Models.FirstOrDefault(model => model.Id == id);

    /// <summary>The catalog model with this id when its file is downloaded, otherwise null.</summary>
    public static ModelInfo? FindDownloaded(this IModelCatalog catalog, IModelStore store, string? id) =>
        catalog.Find(id) is { } model && store.IsDownloaded(model) ? model : null;
}
