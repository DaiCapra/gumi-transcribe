using System.Windows;
using System.Windows.Input;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.History;
using GumiTranscribe.Presentation.HotKey;
using GumiTranscribe.Presentation.Log;
using GumiTranscribe.Presentation.Models;
using GumiTranscribe.Presentation.Settings;

namespace GumiTranscribe.Presentation;

public partial class MainWindow : Window
{
    private const string MaximizeGlyph = "\uE922";
    private const string RestoreGlyph = "\uE923";

    private readonly ISettingsController _settings;
    private readonly TrayIcon _tray;
    private WindowState _stateBeforeMinimize = WindowState.Normal;

    public MainWindow(
        HistoryViewModel history,
        ModelsViewModel models,
        ActiveModelViewModel activeModel,
        HotKeyViewModel hotKey,
        SettingsViewModel settings,
        LogViewModel log,
        ISettingsController settingsController)
    {
        InitializeComponent();

        _settings = settingsController;
        _tray = new TrayIcon(RestoreFromTray, Close);
        Closed += (_, _) => _tray.Dispose();

        HistoryPanel.DataContext = history;
        ModelsPanel.DataContext = models;
        ActiveModelFooter.DataContext = activeModel;
        // async void: an event handler. A failure reaches the app's UI-thread error handler.
        Loaded += async (_, _) => await activeModel.LoadAsync();
        HotKeyPanel.DataContext = hotKey;
        SettingsPanel.DataContext = settings;
        LogPanel.DataContext = log;

        StateChanged += (_, _) => OnStateChanged();
    }

    /// <summary>Shows the window, or starts minimized when the settings say so.</summary>
    public void ShowOnStartup()
    {
        if (!_settings.StartMinimized)
        {
            Show();
        }
        else if (_settings.MinimizeToTray)
        {
            _tray.Visible = true;
        }
        else
        {
            WindowState = WindowState.Minimized;
            Show();
        }
    }

    /// <summary>
    /// Lets the window be dragged from any panel, not just the header. Buttons and tabs
    /// handle their own clicks, so only clicks on empty space arrive here.
    /// </summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnActiveModelClick(object sender, RoutedEventArgs e) => Tabs.SelectedItem = ModelsTab;

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(this);
        }
        else
        {
            SystemCommands.MaximizeWindow(this);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void OnStateChanged()
    {
        if (WindowState != WindowState.Minimized)
        {
            _stateBeforeMinimize = WindowState;
            UpdateMaximizeButton();
            return;
        }

        if (_settings.MinimizeToTray)
        {
            _tray.Visible = true;
            Hide();
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = _stateBeforeMinimize;
        Activate();
        _tray.Visible = false;
    }

    private void UpdateMaximizeButton()
    {
        var maximized = WindowState == WindowState.Maximized;

        MaximizeButton.Content = maximized ? RestoreGlyph : MaximizeGlyph;
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
    }
}
