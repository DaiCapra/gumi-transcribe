using CommunityToolkit.Mvvm.ComponentModel;

namespace GumiTranscribe.Presentation;

/// <summary>
/// Base for a tab's view model. The constructor does no work, so the window opens at once;
/// the tab's content is fetched off the UI thread the first time the tab is shown.
/// </summary>
public abstract partial class LoadableViewModel : ObservableObject
{
    private Task? _load;

    /// <summary>True while content is being fetched; the view shows a spinner.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>True once content is ready; the view shows it.</summary>
    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    /// <summary>Loads the content once. Later calls return the same task.</summary>
    public Task LoadAsync() => _load ??= LoadOnceAsync();

    /// <summary>Fetches the content. Do slow work inside <see cref="Task.Run(Action)"/>.</summary>
    protected abstract Task LoadContentAsync();

    private async Task LoadOnceAsync()
    {
        IsLoading = true;

        try
        {
            await LoadContentAsync();
            IsLoaded = true;
        }
        catch
        {
            // Lets the next visit to the tab try again.
            _load = null;
            throw;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
