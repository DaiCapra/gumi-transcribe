using CommunityToolkit.Mvvm.ComponentModel;

namespace GumiTranscribe.Presentation;

/// <summary>
/// Base for a tab's view model. The constructor does no work, so the window opens at once;
/// the tab's content is fetched off the UI thread the first time the tab is shown.
/// </summary>
public abstract partial class LoadableViewModel : ObservableObject
{
    private Task? _load;

    /// <summary>The UI thread's context, captured when the view model is made; null in tests.</summary>
    protected SynchronizationContext? UiContext { get; } = SynchronizationContext.Current;

    /// <summary>
    /// True while saved values are being shown, so the change handlers that save them
    /// can tell the change came from the controller and not the user.
    /// </summary>
    protected bool IsShowingSaved { get; private set; }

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
    protected void OnUiThread(Action action)
    {
        if (UiContext is null || UiContext == SynchronizationContext.Current)
        {
            action();
        }
        else
        {
            UiContext.Post(_ => action(), null);
        }
    }

    /// <summary>Sets properties from saved values with <see cref="IsShowingSaved"/> on, so they aren't saved back.</summary>
    protected void ShowSaved(Action show)
    {
        IsShowingSaved = true;

        try
        {
            show();
        }
        finally
        {
            IsShowingSaved = false;
        }
    }

    /// <summary>Runs the save, unless the change came from <see cref="ShowSaved"/>.</summary>
    protected Task SaveUnlessShowingAsync(Func<Task> save) => IsShowingSaved ? Task.CompletedTask : save();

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
