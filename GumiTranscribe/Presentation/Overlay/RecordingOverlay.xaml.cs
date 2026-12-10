using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GumiTranscribe.Presentation.Overlay;

/// <summary>
/// Shown at the bottom of the primary screen while recording and transcribing. It never takes focus or clicks,
/// so the text still lands in the app being typed into.
/// </summary>
public partial class RecordingOverlay : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x20;
    private const int WsExToolWindow = 0x80;
    private const int WsExNoActivate = 0x08000000;
    private const uint SwpNoSize = 0x1;
    private const uint SwpNoMove = 0x2;
    private const uint SwpNoActivate = 0x10;
    private static readonly IntPtr HwndTopmost = new(-1);

    /// <summary>Gap between the popup and the taskbar.</summary>
    private const double BottomMargin = 12;

    private readonly RecordingOverlayViewModel _viewModel;
    private readonly DispatcherTimer _timer;

    public RecordingOverlay(RecordingOverlayViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Render, (_, _) => _viewModel.Tick(), Dispatcher);
        _timer.Stop();

        SourceInitialized += (_, _) => MakeClickThrough();
        _viewModel.PropertyChanged += OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RecordingOverlayViewModel.IsVisible) when _viewModel.IsVisible:
                PlaceOnPrimaryScreen();
                Show();
                BringToTop();
                break;

            case nameof(RecordingOverlayViewModel.IsVisible):
                Hide();
                break;

            // The bars only move while recording.
            case nameof(RecordingOverlayViewModel.IsRecording):
                _timer.IsEnabled = _viewModel.IsRecording;
                break;
        }
    }

    private void PlaceOnPrimaryScreen()
    {
        // The primary screen's area without the taskbar.
        var area = SystemParameters.WorkArea;

        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Bottom - Height - BottomMargin;
    }

    private void MakeClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, GwlExStyle);

        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    /// <summary>
    /// Topmost alone can leave it behind other always-on-top windows, such as the taskbar or a video
    /// player, that were raised later. Raising it again on every show keeps it in front without taking focus.
    /// </summary>
    private void BringToTop()
    {
        var handle = new WindowInteropHelper(this).Handle;

        SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr handle, int index, int value);
}

/// <summary>Turns a bar's 0 to 1 value into its height, keeping a small dot when silent.</summary>
public sealed class BarScale : IValueConverter
{
    public static readonly BarScale Instance = new();

    private const double Minimum = 0.12;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Minimum + (1 - Minimum) * (double)value;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
