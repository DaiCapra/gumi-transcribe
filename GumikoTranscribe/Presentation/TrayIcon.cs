using System.Windows;
using Forms = System.Windows.Forms;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation;

/// <summary>The notification-area icon shown while the window is minimized to the tray.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripItem _openItem;
    private readonly Forms.ToolStripItem _exitItem;

    public TrayIcon(Action open, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        _openItem = menu.Items.Add(Strings.Tray_Open, null, (_, _) => open());
        _exitItem = menu.Items.Add(Strings.Tray_Exit, null, (_, _) => exit());
        Translator.Instance.LanguageChanged += OnLanguageChanged;

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Gumiko Transcribe",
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

    /// <summary>Shows a short notification from the tray icon, which must be visible.</summary>
    public void ShowMessage(string text) => _icon.ShowBalloonTip(5000, "Gumiko Transcribe", text, Forms.ToolTipIcon.None);

    public void Dispose()
    {
        Translator.Instance.LanguageChanged -= OnLanguageChanged;
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _openItem.Text = Strings.Tray_Open;
        _exitItem.Text = Strings.Tray_Exit;
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico"));

        using var stream = resource!.Stream;

        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }
}
