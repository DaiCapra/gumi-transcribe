using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GumikoTranscribe.Presentation.Models;

public partial class ModelsView : LoadingView
{
    public ModelsView()
    {
        InitializeComponent();
        ModelList.Loaded += (_, _) => ShowScrollBarGap();
    }

    // A closed language popup opens next time with the whole list.
    private void OnLanguagePopupClosed(object? sender, EventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ModelRowViewModel row })
        {
            row.LanguageSearch = "";
        }
    }

    // The scroll viewer lives in the list's template, out of reach of an ElementName binding, so the header's gap
    // for the scroll bar is bound to it here.
    private void ShowScrollBarGap()
    {
        if (ModelList.Template.FindName("Scroller", ModelList) is ScrollViewer scroller)
        {
            ScrollBarGap.SetBinding(VisibilityProperty, new Binding(nameof(ScrollViewer.ComputedVerticalScrollBarVisibility)) { Source = scroller });
        }
    }
}
