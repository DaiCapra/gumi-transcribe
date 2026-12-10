using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.History;
using GumikoTranscribe.Presentation.HotKey;
using GumikoTranscribe.Presentation.Log;
using GumikoTranscribe.Presentation.Models;
using GumikoTranscribe.Presentation.Settings;
using GumikoTranscribe.Presentation.Update;
using GumikoTranscribe.Presentation.Words;

namespace GumikoTranscribe.Presentation;

public partial class MainWindow : Window
{
    private const string MaximizeGlyph = "\uE922";
    private const string RestoreGlyph = "\uE923";

    private readonly ISettingsController _settings;
    private readonly TrayIcon _tray;
    private WindowState _stateBeforeMinimize = WindowState.Normal;
    private bool _closed;

    public MainWindow(
        HistoryViewModel history,
        ModelsViewModel models,
        ActiveModelViewModel activeModel,
        HotKeyViewModel hotKey,
        SettingsViewModel settings,
        SoundsViewModel sounds,
        WordsViewModel words,
        LogViewModel log,
        UpdateViewModel update,
        ISettingsController settingsController,
        IModelsController modelsController)
    {
        InitializeComponent();

        _settings = settingsController;
        Motion.IsEnabled = () => _settings.Animations;
        // Exit shuts down rather than closing the window, which may never have been shown when starting in the tray.
        _tray = new TrayIcon(BringToFront, () => Application.Current.Shutdown());
        Closed += (_, _) =>
        {
            _closed = true;
            _tray.Dispose();
        };

        HistoryPanel.DataContext = history;
        ModelsPanel.DataContext = models;
        ActiveModelFooter.DataContext = activeModel;
        // async void: an event handler. A failure reaches the app's UI-thread error handler.
        Loaded += async (_, _) => await activeModel.LoadAsync();
        SettingsPanel.HotKeyPanel.DataContext = hotKey;
        SettingsPanel.DataContext = settings;
        SettingsPanel.SoundsPanel.DataContext = sounds;
        WordsPanel.DataContext = words;
        LogPanel.DataContext = log;
        AboutPanel.ShowModels(modelsController.GetCredits());
        AboutPanel.ShowVersion(update.CurrentVersion);
        VersionText.Text = update.CurrentVersion;
        AboutPanel.UpdatePanel.DataContext = update;
        UpdateButton.DataContext = update;
        update.RestartRequested += () => Application.Current.Shutdown();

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

    /// <summary>
    /// Hides the window to the tray, so the hotkey keeps working, or quits when the settings say so. Only the
    /// button does this: Alt+F4, the taskbar and the tray's Exit close the window and quit.
    /// </summary>
    // async void: an event handler. A failure reaches the app's UI-thread error handler.
    private async void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (!_settings.CloseToTray)
        {
            SystemCommands.CloseWindow(this);
            return;
        }

        _tray.Visible = true;
        Hide();

        if (!_settings.CloseToTrayHintShown)
        {
            _tray.ShowMessage(Strings.Tray_StillRunning);
            await _settings.SetCloseToTrayHintShownAsync();
        }
    }

    private void OnStateChanged()
    {
        if (WindowState != WindowState.Minimized)
        {
            if (_stateBeforeMinimize == WindowState.Maximized && WindowState == WindowState.Normal)
            {
                CenterOnScreen();
            }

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

    /// <summary>Shows the window in front, from the tray, the taskbar or behind other windows.</summary>
    public void BringToFront()
    {
        // Starting the app again while this copy is shutting down wakes it after the window has closed,
        // and a closed window can't be shown again.
        if (_closed)
        {
            return;
        }

        Show();
        WindowState = _stateBeforeMinimize;
        Activate();
        _tray.Visible = false;
    }

    /// <summary>Centers the window in the work area of the screen it is on.</summary>
    private void CenterOnScreen()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var source = PresentationSource.FromVisual(this);

        if (handle == IntPtr.Zero || source?.CompositionTarget is null)
        {
            return;
        }

        // The screen's work area is in device pixels; the window is placed in DIPs.
        var pixels = Forms.Screen.FromHandle(handle).WorkingArea;
        var toDips = source.CompositionTarget.TransformFromDevice;
        var topLeft = toDips.Transform(new Point(pixels.Left, pixels.Top));
        var bottomRight = toDips.Transform(new Point(pixels.Right, pixels.Bottom));

        Left = topLeft.X + (bottomRight.X - topLeft.X - Width) / 2;
        Top = topLeft.Y + (bottomRight.Y - topLeft.Y - Height) / 2;
    }

    private void UpdateMaximizeButton()
    {
        var maximized = WindowState == WindowState.Maximized;

        MaximizeButton.Content = maximized ? RestoreGlyph : MaximizeGlyph;
        Translator.Bind(MaximizeButton, ToolTipProperty, maximized ? nameof(Strings.Window_Restore) : nameof(Strings.Window_Maximize));
    }
}
