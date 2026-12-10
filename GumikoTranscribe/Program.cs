using System.IO;
using System.Windows;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;
using Velopack;

namespace GumikoTranscribe;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Must run first: when the installer or updater starts the app to run its hooks, this handles them and exits.
        // The first run after installing asks whether to start with Windows; updates don't ask again.
        // Uninstalling removes it, as it would otherwise point at the deleted exe, and asks whether to delete the
        // user's files too.
        var firstRun = false;
        VelopackApp.Build()
            .OnFirstRun(_ => firstRun = true)
            .OnBeforeUninstallFastCallback(_ =>
            {
                RemoveStartWithWindows();
                AskToDeleteData();
            })
            .Run();

        // A second copy only wakes the first, which shows its window.
        using var instance = SingleInstance.Claim();

        if (instance is null)
        {
            return;
        }

        // Before anything writes to the new folder, so the settings, models and history come along.
        // If the old app still has files open, starting empty is better than not starting.
        try
        {
            AppPaths.Default.MoveFrom(AppPaths.OldRoot);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        var app = new App { AskStartWithWindows = firstRun };
        app.InitializeComponent();
        instance.OnWake(() => app.Dispatcher.BeginInvoke(app.BringToFront));

        // Shutting down can take a while, such as unloading a model. Letting go of the claim as soon as the
        // window closes means a copy started meanwhile runs, rather than waking this one and exiting.
        app.MainWindowClosed += instance.Dispose;
        app.Run();
    }

    // Velopack keeps the files outside its install folder, so the settings, history and models stay unless the
    // user says otherwise. The hook is stopped after 30 seconds, so a question left unanswered keeps them.
    // The text is in Windows' language, as the app's own language setting isn't loaded here.
    private static void AskToDeleteData()
    {
        var answer = MessageBox.Show(
            Strings.Uninstall_DeleteData,
            "Gumiko Transcribe",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
        {
            AppPaths.Default.Delete();
            new AppPaths(AppPaths.OldRoot).Delete();
        }
    }

    // A hook that throws would fail the uninstall, which matters more than this setting.
    private static void RemoveStartWithWindows()
    {
        try
        {
            new StartupRegistration().SetEnabled(false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
        }
    }
}
