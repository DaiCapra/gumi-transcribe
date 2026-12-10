using GumiTranscribe.Data;
using Velopack;

namespace GumiTranscribe;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Must run first: when the installer or updater starts the app to run its hooks, this handles them and exits.
        VelopackApp.Build().Run();

        // A second copy only wakes the first, which shows its window.
        using var instance = SingleInstance.Claim();

        if (instance is null)
        {
            return;
        }

        var app = new App();
        app.InitializeComponent();
        instance.OnWake(() => app.Dispatcher.BeginInvoke(app.BringToFront));
        app.Run();
    }
}
