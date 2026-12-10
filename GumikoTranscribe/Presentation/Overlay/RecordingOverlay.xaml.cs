using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GumikoTranscribe.Presentation.Overlay;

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

    /// <summary>How long the check stays up after a clip worked.</summary>
    private static readonly TimeSpan DoneDuration = TimeSpan.FromMilliseconds(700);

    private readonly RecordingOverlayViewModel _viewModel;
    private readonly DispatcherTimer _barsTimer;
    private readonly DispatcherTimer _dismissTimer;

    // The words of the text so far as last shown, to tell which are new.
    private string[] _shownWords = [];

    // Where the newest words, shown in the accent, start in _shownWords, and the brush they are drawn with.
    private int _accentFrom;
    private Brush? _arriving;

    public RecordingOverlay(RecordingOverlayViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _barsTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Render, (_, _) => _viewModel.Tick(), Dispatcher);
        _barsTimer.Stop();

        _dismissTimer = new DispatcherTimer(ErrorDuration, DispatcherPriority.Normal, (_, _) => _viewModel.Dismiss(), Dispatcher);
        _dismissTimer.Stop();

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

            // An error or the check hides on its own, restarted each time, so a new error gets its full time.
            case nameof(RecordingOverlayViewModel.IsFailed) or nameof(RecordingOverlayViewModel.IsDone):
                _dismissTimer.Stop();
                _dismissTimer.Interval = _viewModel.IsFailed ? ErrorDuration : DoneDuration;
                _dismissTimer.IsEnabled = _viewModel.IsFailed || _viewModel.IsDone;
                break;

            case nameof(RecordingOverlayViewModel.Partial):
                ShowPartial();
                break;
        }
    }

    /// <summary>
    /// Shows the text so far. The newest words fade in, in the accent, and stay in it until newer words arrive;
    /// then they fade into their own color. Words the preview changed its mind about count as new.
    /// </summary>
    private void ShowPartial()
    {
        var finished = Words(_viewModel.PartialFinished);
        var words = finished.Concat(Words(_viewModel.PartialUnfinished)).ToArray();
        var match = NewWords.Find(_shownWords, words);
        var added = match.Count < words.Length;

        // Where last time's accented words now start, as words may have been cut from the front.
        var accentFrom = Math.Max(0, _accentFrom - match.Start);

        var muted = (Brush)FindResource("MutedTextBrush");

        // Finished words sit a touch below full text brightness, so they don't glare.
        var text = Blend((SolidColorBrush)FindResource("TextBrush"), (SolidColorBrush)muted, 0.1);
        var highlight = ((SolidColorBrush)FindResource("SelectionBrush")).Color;

        // When new words arrive, last time's accented words settle into their color.
        var settlingText = added ? Motion.Settling(highlight, text) : text;
        var settlingMuted = added ? Motion.Settling(highlight, muted) : muted;

        if (added)
        {
            _arriving = Motion.Arriving(highlight);
        }

        PartialLines.Inlines.Clear();
        Run? last = null;
        var start = FirstFitting(words);

        for (var i = start; i < words.Length; i++)
        {
            var isFinished = i < finished.Length;
            var color = isFinished ? text : muted;
            var accented = i >= accentFrom;
            var isNew = i >= match.Count;

            // New words, and last time's while nothing newer came, are in the accent.
            var brush = isNew || (accented && !added) ? _arriving ?? color
                : accented ? (isFinished ? settlingText : settlingMuted)
                : color;
            var before = i == 0 ? "" : i == start ? Ellipsis : " ";

            // The newest words are also a little bolder, while they are in the accent.
            var weight = brush == _arriving ? FontWeights.SemiBold : FontWeights.Normal;

            if (isNew && _arriving is not null)
            {
                // Its own element, so it can pop from a little bigger without moving the text around it.
                var popping = new TextBlock { Text = words[i], Foreground = brush, FontWeight = weight };
                Motion.PopDown(popping);

                AddText(ref last, before, brush, weight);
                PartialLines.Inlines.Add(new InlineUIContainer(popping) { BaselineAlignment = BaselineAlignment.Baseline });
                last = null;
            }
            else
            {
                AddText(ref last, before + words[i], brush, weight);
            }
        }

        _shownWords = words;
        _accentFrom = added ? match.Count : Math.Min(accentFrom, words.Length);
    }

    /// <summary>Adds text to the last run when it looks the same, so a long text stays a handful of runs.</summary>
    private void AddText(ref Run? last, string text, Brush brush, FontWeight weight)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (last?.Foreground == brush && last.FontWeight == weight)
        {
            last.Text += text;
        }
        else
        {
            last = new Run(text) { Foreground = brush, FontWeight = weight };
            PartialLines.Inlines.Add(last);
        }
    }

    /// <summary>A brush <paramref name="amount"/> of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static SolidColorBrush Blend(SolidColorBrush from, SolidColorBrush to, double amount)
    {
        static byte Mix(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t);

        var (a, b) = (from.Color, to.Color);
        var brush = new SolidColorBrush(Color.FromArgb(Mix(a.A, b.A, amount), Mix(a.R, b.R, amount), Mix(a.G, b.G, amount), Mix(a.B, b.B, amount)));
        brush.Freeze();
        return brush;
    }

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Put before the text so far when its start is cut.</summary>
    private const string Ellipsis = "…";

    /// <summary>
    /// The first word to show so the text so far fits its lines: 0 when it all fits, otherwise the latest words
    /// that fit after an <see cref="Ellipsis"/>.
    /// </summary>
    private int FirstFitting(string[] words)
    {
        if (words.Length == 0 || Fits(words, 0))
        {
            return 0;
        }

        // The fewest words cut, found by halving: cutting more words never makes the text taller.
        var low = 1;
        var high = words.Length - 1;

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (Fits(words, middle))
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return low;
    }

    private bool Fits(string[] words, int start)
    {
        var text = (start > 0 ? Ellipsis : "") + string.Join(' ', words, start, words.Length - start);
        var typeface = new Typeface(PartialLines.FontFamily, PartialLines.FontStyle, PartialLines.FontWeight, PartialLines.FontStretch);
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, PartialLines.FlowDirection, typeface,
            PartialLines.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = PartialWidth(),
            LineHeight = PartialLines.LineHeight,
        };

        return formatted.Height <= PartialClip.MaxHeight + 0.5;
    }

    /// <summary>The widest the text so far can be: the window less the box's border and padding.</summary>
    private double PartialWidth() =>
        Width - PartialBox.BorderThickness.Left - PartialBox.BorderThickness.Right
            - PartialBox.Padding.Left - PartialBox.Padding.Right;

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

/// <summary>Turns a bar's 0 to 1 value into its opacity: louder bars glow brighter.</summary>
public sealed class BarOpacity : IValueConverter
{
    public static readonly BarOpacity Instance = new();

    private const double Minimum = 0.45;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Minimum + (1 - Minimum) * Math.Min(1, (double)value * 1.4);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
