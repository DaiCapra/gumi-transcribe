using System.Windows;
using System.Windows.Controls;

namespace GumikoTranscribe.Presentation;

/// <summary>Base for a tab's view: starts loading its view model when the tab is first shown.</summary>
public class LoadingView : UserControl
{
    public LoadingView()
    {
        Loaded += OnLoaded;
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoadableViewModel viewModel)
        {
            await viewModel.LoadAsync();
        }
    }
}
