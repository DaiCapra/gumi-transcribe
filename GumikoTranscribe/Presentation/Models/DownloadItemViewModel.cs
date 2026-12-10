using CommunityToolkit.Mvvm.ComponentModel;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Models;

/// <summary>A download shown under the active model: running, or stopped part-way and waiting to resume.</summary>
public sealed partial class DownloadItemViewModel(string id) : ObservableObject
{
    public string Id { get; } = id;

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    /// <summary>How much is downloaded, 0 to 100.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    public partial double Percent { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStopped), nameof(ResumeText))]
    public partial bool IsRunning { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumeText))]
    public partial bool HasError { get; private set; }

    public bool IsStopped => !IsRunning;

    public string PercentText => $"{Math.Floor(Percent):0}%";

    public string ResumeText => HasError ? Strings.Models_Retry : Strings.Models_Resume;

    /// <summary>Shows the button text again, in a new display language.</summary>
    public void Refresh() => OnPropertyChanged(nameof(ResumeText));

    public void Update(ModelState state)
    {
        Name = state.Name;
        Percent = state.SizeBytes > 0 ? Math.Clamp(state.DownloadedBytes * 100.0 / state.SizeBytes, 0, 100) : 0;
        IsRunning = state.Status == ModelStatus.Downloading;
        HasError = !string.IsNullOrEmpty(state.Error);
    }
}
