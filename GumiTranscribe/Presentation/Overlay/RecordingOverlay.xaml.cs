using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GumiTranscribe.Presentation.Overlay;

/// <summary>
/// Shown at the bottom of the primary screen while recording and transcribing. It never takes focus, even when
/// its close button is clicked, so the text still lands in the app being typed into.
/// </summary>
public partial class RecordingOverlay : Window
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x80;
    private const int WsExNoActivate = 0x08000000;
    private const uint SwpNoSize = 0x1;
    private const uint SwpNoMove = 0x2;
    private const uint SwpNoActivate = 0x10;
    private static readonly IntPtr HwndTopmost = new(-1);

    /// <summary>Gap between the popup and the taskbar.</summary>
    private const double BottomMargin = 12;

    /// <summary>How long an error stays up before the popup hides on its own.</summary>
    private static readonly TimeSpan ErrorDuration = TimeSpan.FromSeconds(4);

    private readonly RecordingOverlayViewModel _viewModel;
    private readonly DispatcherTimer _barsTimer;
    private readonly DispatcherTimer _errorTimer;

    public RecordingOverlay(RecordingOverlayViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _barsTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Render, (_, _) => _viewModel.Tick(), Dispatcher);
        _barsTimer.Stop();

        _errorTimer = new DispatcherTimer(ErrorDuration, DispatcherPriority.Normal, (_, _) => _viewModel.Dismiss(), Dispatcher);
        _errorTimer.Stop();

        PartialLines.SizeChanged += (_, _) => FadeOverflow();

        SourceInitialized += (_, _) => MakeNonActivating();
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
                Motion.PopIn(Body);
                break;

            case nameof(RecordingOverlayViewModel.IsVisible):
                Motion.PopOut(Body, Hide);
                break;

            // The bars only move while recording.
            case nameof(RecordingOverlayViewModel.IsRecording):
                _barsTimer.IsEnabled = _viewModel.IsRecording;
                break;

            // Restarted for each error, so a new one gets its full time.
            case nameof(RecordingOverlayViewModel.IsFailed):
                _errorTimer.Stop();
                _errorTimer.IsEnabled = _viewModel.IsFailed;
                break;
        }
    }

    /// <summary>Fades the top of the text so far when it is taller than its lines, so the cut doesn't look sharp.</summary>
    private void FadeOverflow()
    {
        PartialClip.OpacityMask = PartialLines.ActualHeight > PartialClip.MaxHeight ? OverflowFade : null;
    }

    private static readonly Brush OverflowFade = CreateOverflowFade();

    private static Brush CreateOverflowFade()
    {
        var brush = new LinearGradientBrush(
            new GradientStopCollection { new(Colors.Transparent, 0), new(Colors.Black, 0.35), new(Colors.Black, 1) },
            new Point(0, 0),
            new Point(0, 1));
        brush.Freeze();

        return brush;
    }

    private void PlaceOnPrimaryScreen()
    {
        // The primary screen's area without the taskbar.
        var area = SystemParameters.WorkArea;

        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Bottom - Height - BottomMargin;
    }

    private void MakeNonActivating()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, GwlExStyle);

        SetWindowLong(handle, GwlExStyle, style | WsExToolWindow | WsExNoActivate);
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
