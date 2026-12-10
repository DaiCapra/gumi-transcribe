namespace GumikoTranscribe.Data;

/// <summary>The models the app offers for download.</summary>
public interface IModelCatalog
{
    IReadOnlyList<ModelInfo> Models { get; }
}
