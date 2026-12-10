using System.Windows;
using System.Windows.Input;
using ParrotStt.Presentation.Log;
using ParrotStt.Presentation.Models;
using ParrotStt.Presentation.Settings;

namespace ParrotStt.Presentation;

public partial class MainWindow : Window
{
    private const string MaximizeGlyph = "\uE922";
    private const string RestoreGlyph = "\uE923";

    public MainWindow(ModelsViewModel models, SettingsViewModel settings, LogViewModel log)
    {
        InitializeComponent();

        ModelsPanel.DataContext = models;
        SettingsPanel.DataContext = settings;
        LogPanel.DataContext = log;

        StateChanged += (_, _) => UpdateMaximizeButton();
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

    private void UpdateMaximizeButton()
    {
        var maximized = WindowState == WindowState.Maximized;

        MaximizeButton.Content = maximized ? RestoreGlyph : MaximizeGlyph;
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
    }
}
