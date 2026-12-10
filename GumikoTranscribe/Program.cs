using GumikoTranscribe.Data;
using Velopack;

namespace GumikoTranscribe;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Must run first: when the installer or updater starts the app to run its hooks, this handles them and exits.
        // Uninstalling removes "start with Windows", which would otherwise point at the deleted exe.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => new StartupRegistration().SetEnabled(false))
            .Run();

        // A second copy only wakes the first, which shows its window.
        using var instance = SingleInstance.Claim();

        if (instance is null)
        {
            return;
        }

        var app = new App();
        app.InitializeComponent();
        instance.OnWake(() => app.Dispatcher.BeginInvoke(app.BringToFront));

        // Shutting down can take a while, such as unloading a model. Letting go of the claim as soon as the
        // window closes means a copy started meanwhile runs, rather than waking this one and exiting.
        app.MainWindowClosed += instance.Dispose;
        app.Run();
    }
}
