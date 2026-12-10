using CommunityToolkit.Mvvm.ComponentModel;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Models;

public sealed partial class ModelRowViewModel : ObservableObject
{
    private const double BytesPerMegabyte = 1024 * 1024;

    public ModelRowViewModel(ModelState state)
    {
        Id = state.Id;
        Update(state);
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    [ObservableProperty]
    public partial string Description { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText), nameof(Progress), nameof(ProgressText))]
    public partial long SizeBytes { get; private set; }

    /// <summary>Rough speed, 0 to 100, higher is faster.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedText))]
    public partial int SpeedScore { get; private set; }

    /// <summary>Rough accuracy, 0 to 100, higher is more accurate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccuracyText))]
    public partial int AccuracyScore { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress), nameof(ProgressText), nameof(DownloadText), nameof(ShowProgress))]
    public partial long DownloadedBytes { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(CanDownload), nameof(IsDownloading), nameof(CanSetActive), nameof(IsActive), nameof(CanDelete),
        nameof(DownloadText), nameof(ShowProgress))]
    public partial ModelStatus Status { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(DownloadText))]
    public partial string? Error { get; private set; }

    /// <summary>False when the search box filters this row out.</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; set; } = true;

    public string SizeText => $"{Math.Round(SizeBytes / BytesPerMegabyte):0} MB";

    public string SpeedText => $"Speed {SpeedScore} of 100";

    public string AccuracyText => $"Accuracy {AccuracyScore} of 100";

    /// <summary>Download progress, 0 to 100.</summary>
    public double Progress => SizeBytes > 0 ? Math.Clamp(DownloadedBytes * 100.0 / SizeBytes, 0, 100) : 0;

    public string ProgressText => $"{Math.Floor(Progress):0}%";

    public bool CanDownload => Status == ModelStatus.NotDownloaded;

    public bool IsDownloading => Status == ModelStatus.Downloading;

    /// <summary>True while downloading and while a cancelled download waits to be resumed.</summary>
    public bool ShowProgress => IsDownloading || (CanDownload && DownloadedBytes > 0);

    public bool CanSetActive => Status == ModelStatus.Downloaded;

    public bool IsActive => Status == ModelStatus.Active;

    public bool CanDelete => Status is ModelStatus.Downloaded or ModelStatus.Active;

    public bool HasError => !string.IsNullOrEmpty(Error);

    public string DownloadText => HasError ? "Retry" : DownloadedBytes > 0 ? "Resume" : "Download";

    public void Update(ModelState state)
    {
        Name = state.Name;
        Description = state.Description;
        SizeBytes = state.SizeBytes;
        SpeedScore = state.SpeedScore;
        AccuracyScore = state.AccuracyScore;
        DownloadedBytes = state.DownloadedBytes;
        Status = state.Status;
        Error = state.Error;
    }
}
