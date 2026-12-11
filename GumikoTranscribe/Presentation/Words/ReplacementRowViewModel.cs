using CommunityToolkit.Mvvm.ComponentModel;

namespace GumikoTranscribe.Presentation.Words;

/// <summary>One replacement being edited: the words the model writes, and what to write instead.</summary>
public sealed partial class ReplacementRowViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Heard { get; set; } = "";

    [ObservableProperty]
    public partial string Written { get; set; } = "";
}
