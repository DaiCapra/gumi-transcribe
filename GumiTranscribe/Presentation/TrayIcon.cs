using System.Windows;
using Forms = System.Windows.Forms;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation;

/// <summary>The notification-area icon shown while the window is minimized to the tray.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public TrayIcon(Action open, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Strings.Tray_Open, null, (_, _) => open());
        menu.Items.Add(Strings.Tray_Exit, null, (_, _) => exit());

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Gumi Transcribe",
            ContextMenuStrip = menu,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                open();
            }
        };
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico"));

        using var stream = resource!.Stream;

        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }
}
