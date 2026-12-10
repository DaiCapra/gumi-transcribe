namespace GumikoTranscribe.Presentation.Models;

public enum ModelSortColumn
{
    /// <summary>Active, then downloaded, then downloading, then not downloaded.</summary>
    Status,

    /// <summary>Favorites, then the rest.</summary>
    Favorite,
    Name,
    Size,
    Speed,
    Accuracy,
}
