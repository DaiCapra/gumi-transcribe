using System.Windows.Controls;

namespace GumikoTranscribe.Presentation.Languages;

/// <summary>The view for a <see cref="LanguagePickerViewModel"/>, which it takes as its DataContext.</summary>
public partial class LanguagePicker : UserControl
{
    public LanguagePicker()
    {
        InitializeComponent();
    }

    private void OnPopupOpened(object? sender, EventArgs e) => SearchBox.Focus();
}
