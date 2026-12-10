using CommunityToolkit.Mvvm.ComponentModel;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// Base for a tab's view model. The constructor does no work, so the window opens at once;
/// the tab's content is fetched off the UI thread the first time the tab is shown.
/// </summary>
public abstract partial class LoadableViewModel : ObservableObject
{
    private Task? _load;
    private bool _showingSaved;

    /// <summary>The UI thread, captured when the view model is made.</summary>
    protected UiThread Ui { get; } = new();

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

    /// <summary>Runs the action on the UI thread: at once when already there, otherwise posted to it.</summary>
    protected void OnUiThread(Action action) => Ui.Run(action);

    /// <summary>
    /// Sets properties from saved values, so the change handlers that save them can tell the change
    /// came from the controller and not the user, and don't save it back.
    /// </summary>
    protected void ShowSaved(Action show)
    {
        _showingSaved = true;

        try
        {
            show();
        }
        finally
        {
            _showingSaved = false;
        }
    }

    /// <summary>
    /// Runs the save, unless the change came from <see cref="ShowSaved"/>. For a setting's change handler.
    /// </summary>
    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    protected async void Save(Func<Task> save)
    {
        if (!_showingSaved)
        {
            await save();
        }
    }

    /// <summary>
    /// Fetches the content again on the UI thread, once it has been loaded. For a controller's change event,
    /// which can come from any thread.
    /// </summary>
    protected void RefreshWhenLoaded(Func<Task> refresh)
    {
        if (IsLoaded)
        {
            OnUiThread(() => _ = refresh());
        }
    }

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
