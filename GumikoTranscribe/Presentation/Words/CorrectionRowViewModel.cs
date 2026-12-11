using CommunityToolkit.Mvvm.ComponentModel;

namespace GumikoTranscribe.Presentation.Words;

/// <summary>One corrected sentence being edited: what the model wrote, and what was said.</summary>
public sealed partial class CorrectionRowViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Wrote { get; set; } = "";

    [ObservableProperty]
    public partial string Meant { get; set; } = "";
}
