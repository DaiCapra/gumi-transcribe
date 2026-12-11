using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GumikoTranscribe.Presentation;

/// <summary>Animations that answer something done: a click confirmed, a value reached, a row removed.</summary>
public static partial class Motion
{
    /// <summary>How long a button shows its <see cref="ConfirmProperty"/> content after a click.</summary>
    private static readonly TimeSpan ConfirmTime = TimeSpan.FromSeconds(1.2);

    private static readonly Duration PulseDuration = TimeSpan.FromMilliseconds(900);

    /// <summary>
    /// How long a progress bar takes to reach a new value: about as often as downloads report progress, so the bar
    /// moves steadily instead of restarting a longer glide before it ends.
    /// </summary>
    private static readonly Duration ProgressDuration = TimeSpan.FromMilliseconds(100);

    /// <summary>A slight overshoot, so a popping check lands with a little bounce.</summary>
    private static readonly IEasingFunction PopEase = Freeze(new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut });

    private static readonly IEasingFunction PulseEase = Freeze(new SineEase { EasingMode = EasingMode.EaseInOut });

    private static readonly Point Center = new(0.5, 0.5);

    /// <summary>How far a <see cref="PulseProperty"/> element fades at the low point of each beat.</summary>
    private const double PulseOpacity = 0.35;

    /// <summary>
    /// On a button: the content shown for a moment after each click, such as a check icon or "Copied",
    /// before the button's own content comes back. It shows even with animations off, as it says the click worked.
    /// </summary>
    public static readonly DependencyProperty ConfirmProperty = Attached<object>("Confirm", OnConfirmChanged);

    public static object? GetConfirm(DependencyObject element) => element.GetValue(ConfirmProperty);

    public static void SetConfirm(DependencyObject element, object? value) => element.SetValue(ConfirmProperty, value);

    /// <summary>The button's own content while it shows its confirmation: a binding or a plain value.</summary>
    private static readonly DependencyProperty ConfirmRestoreProperty = Attached<object>("ConfirmRestore");

    private static readonly DependencyProperty ConfirmTimerProperty = Attached<DispatcherTimer>("ConfirmTimer");

    private static void OnConfirmChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is ButtonBase button)
        {
            button.Click -= OnConfirmClick;
            button.Click += OnConfirmClick;
        }
    }

    private static void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        var button = (ButtonBase)sender;

        if (button.GetValue(ConfirmTimerProperty) is not DispatcherTimer timer)
        {
            timer = new DispatcherTimer(ConfirmTime, DispatcherPriority.Normal, (_, _) => EndConfirm(button), button.Dispatcher);
            button.SetValue(ConfirmTimerProperty, timer);
        }

        // A second click while confirming only shows it for longer.
        if (!timer.IsEnabled)
        {
            var own = button.ReadLocalValue(ContentControl.ContentProperty);
            button.SetValue(ConfirmRestoreProperty, own is BindingExpressionBase binding ? binding.ParentBindingBase : own);
            button.Content = GetConfirm(button);
            PopCentered(button);
        }

        timer.Stop();
        timer.Start();
    }

    private static void EndConfirm(ButtonBase button)
    {
        ((DispatcherTimer)button.GetValue(ConfirmTimerProperty)).Stop();

        switch (button.GetValue(ConfirmRestoreProperty))
        {
            case BindingBase binding:
                button.SetBinding(ContentControl.ContentProperty, binding);
                break;

            case var own when own == DependencyProperty.UnsetValue:
                button.ClearValue(ContentControl.ContentProperty);
                break;

            case var own:
                button.Content = own;
                break;
        }

        button.ClearValue(ConfirmRestoreProperty);
    }

    /// <summary>Grows the element in from a little smaller each time this turns true, e.g. a check mark.</summary>
    public static readonly DependencyProperty PopProperty = Attached<bool>("Pop", OnPopChanged);

    public static bool GetPop(DependencyObject element) => (bool)element.GetValue(PopProperty);

    public static void SetPop(DependencyObject element, bool value) => element.SetValue(PopProperty, value);

    private static void OnPopChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        // Already in place when first shown.
        if (element is FrameworkElement { IsLoaded: true } target && (bool)e.NewValue)
        {
            PopCentered(target);
        }
    }

    /// <summary>How much bigger a word starts when it <see cref="PopDown"/>s into place.</summary>
    private const double PopDownScale = 1.15;

    /// <summary>
    /// Shrinks the element from a little bigger to its size, anchored at its bottom, e.g. a word that just arrived.
    /// Only drawn bigger, so the layout around it never moves.
    /// </summary>
    public static void PopDown(FrameworkElement target)
    {
        if (!IsOn)
        {
            return;
        }

        var scale = ScaleOf(target, BottomCenter);
        StartScale(scale, new DoubleAnimation(PopDownScale, 1, QuickDuration) { EasingFunction = EaseOut });
    }

    /// <summary>How much bigger the element grows at the top of a <see cref="Bump"/>.</summary>
    private const double BumpScale = 1.2;

    private static readonly Duration BumpDuration = TimeSpan.FromMilliseconds(320);

    /// <summary>
    /// Grows a small element, such as the recording dot, and settles it back about its center, to mark that
    /// something is ready, such as the microphone once it has started. Only drawn bigger, so the layout around
    /// it never moves.
    /// </summary>
    public static void Bump(FrameworkElement target)
    {
        if (!IsOn)
        {
            return;
        }

        var scale = ScaleOf(target, Center);
        var bump = new DoubleAnimationUsingKeyFrames { Duration = BumpDuration };
        bump.KeyFrames.Add(new EasingDoubleKeyFrame(BumpScale, KeyTime.FromPercent(0.35), EaseOut));
        bump.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1), EaseOut));

        Start(scale, ScaleTransform.ScaleXProperty, bump);
        Start(scale, ScaleTransform.ScaleYProperty, bump.Clone());
    }

    private static void PopCentered(FrameworkElement target)
    {
        if (!IsOn)
        {
            return;
        }

        var scale = ScaleOf(target, Center);
        StartScale(scale, new DoubleAnimation(0.6, 1, QuickDuration) { EasingFunction = PopEase });
        Start(target, UIElement.OpacityProperty, Appear(QuickDuration));
    }

    private static readonly Duration WordFadeDuration = TimeSpan.FromMilliseconds(350);
    private static readonly Duration WordSettleDuration = TimeSpan.FromMilliseconds(600);

    /// <summary>
    /// A brush for text that just arrived: it fades in from clear in <paramref name="highlight"/>, and stays in it.
    /// Null with animations off, as the text then shows in its own color at once.
    /// </summary>
    public static Brush? Arriving(Color highlight)
    {
        if (!IsOn)
        {
            return null;
        }

        var brush = new SolidColorBrush(highlight);
        Start(brush, Brush.OpacityProperty, new DoubleAnimation(0, 1, WordFadeDuration) { EasingFunction = EaseOut });

        return brush;
    }

    /// <summary>
    /// A brush for text that was <see cref="Arriving"/> and has been followed by newer text: it fades from
    /// <paramref name="highlight"/> into the color of <paramref name="settled"/>. With animations off, that brush.
    /// </summary>
    public static Brush Settling(Color highlight, Brush settled)
    {
        if (!IsOn || settled is not SolidColorBrush solid)
        {
            return settled;
        }

        var brush = new SolidColorBrush(highlight);
        Start(brush, SolidColorBrush.ColorProperty, new ColorAnimation(solid.Color, WordSettleDuration) { EasingFunction = EaseOut });

        return brush;
    }

    /// <summary>Fades the element softly in and out, over and over, while it is shown, e.g. a recording dot.</summary>
    public static readonly DependencyProperty PulseProperty = Attached<bool>("Pulse", OnPulseChanged);

    public static bool GetPulse(DependencyObject element) => (bool)element.GetValue(PulseProperty);

    public static void SetPulse(DependencyObject element, bool value) => element.SetValue(PulseProperty, value);

    private static void OnPulseChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not UIElement target)
        {
            return;
        }

        target.IsVisibleChanged -= OnPulseVisibleChanged;

        if ((bool)e.NewValue)
        {
            target.IsVisibleChanged += OnPulseVisibleChanged;
        }

        UpdatePulse(target);
    }

    private static void OnPulseVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdatePulse((UIElement)sender);

    /// <summary>Beats only while shown, so a hidden element costs no frames.</summary>
    private static void UpdatePulse(UIElement target)
    {
        if (target.IsVisible && GetPulse(target) && IsOn)
        {
            target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, PulseOpacity, PulseDuration)
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = PulseEase,
            });
        }
        else
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
        }
    }

    /// <summary>
    /// On a progress bar, in place of binding Value: the bar glides to each new value instead of jumping.
    /// </summary>
    public static readonly DependencyProperty SmoothValueProperty = Attached<double>("SmoothValue", OnSmoothValueChanged);

    public static double GetSmoothValue(DependencyObject element) => (double)element.GetValue(SmoothValueProperty);

    public static void SetSmoothValue(DependencyObject element, double value) => element.SetValue(SmoothValueProperty, value);

    private static void OnSmoothValueChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is RangeBase bar)
        {
            var value = (double)e.NewValue;

            // Linear, as the next value soon follows. Gliding back down, e.g. a new download starting over, would
            // look like progress lost.
            AnimateTo(bar, RangeBase.ValueProperty, value, ProgressDuration, easing: null, bar.IsLoaded && value > bar.Value);
        }
    }

    /// <summary>
    /// On a button, in place of Command: the command to run once the row the button is in has faded and closed,
    /// or once <see cref="FadeTargetProperty"/> has faded. Runs at once with animations off.
    /// </summary>
    public static readonly DependencyProperty CommandAfterFadeProperty = Attached<ICommand>("CommandAfterFade", OnCommandAfterFadeChanged);

    public static ICommand? GetCommandAfterFade(DependencyObject element) => (ICommand?)element.GetValue(CommandAfterFadeProperty);

    public static void SetCommandAfterFade(DependencyObject element, ICommand? value) => element.SetValue(CommandAfterFadeProperty, value);

    public static readonly DependencyProperty CommandAfterFadeParameterProperty = Attached<object>("CommandAfterFadeParameter");

    public static object? GetCommandAfterFadeParameter(DependencyObject element) => element.GetValue(CommandAfterFadeParameterProperty);

    public static void SetCommandAfterFadeParameter(DependencyObject element, object? value) => element.SetValue(CommandAfterFadeParameterProperty, value);

    /// <summary>
    /// What fades before <see cref="CommandAfterFadeProperty"/> runs, when not the button's row: a list, which comes
    /// back as soon as its items change.
    /// </summary>
    public static readonly DependencyProperty FadeTargetProperty = Attached<ItemsControl>("FadeTarget");

    public static ItemsControl? GetFadeTarget(DependencyObject element) => (ItemsControl?)element.GetValue(FadeTargetProperty);

    public static void SetFadeTarget(DependencyObject element, ItemsControl? value) => element.SetValue(FadeTargetProperty, value);

    private static void OnCommandAfterFadeChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is ButtonBase button)
        {
            button.Click -= OnCommandAfterFadeClick;
            button.Click += OnCommandAfterFadeClick;
        }
    }

    private static void OnCommandAfterFadeClick(object sender, RoutedEventArgs e)
    {
        var button = (ButtonBase)sender;
        var command = GetCommandAfterFade(button);
        var parameter = GetCommandAfterFadeParameter(button);

        if (command is null || !command.CanExecute(parameter))
        {
            return;
        }

        void Run() => command.Execute(parameter);

        if (!IsOn)
        {
            Run();
        }
        else if (GetFadeTarget(button) is { } list)
        {
            FadeOutList(list, Run);
        }
        else if (ItemsControl.ContainerFromElement(null, button) is FrameworkElement row)
        {
            CloseRow(row, Run);
        }
        else
        {
            Run();
        }
    }

    /// <summary>Fades the row out and closes the gap it leaves, then runs <paramref name="done"/>.</summary>
    private static void CloseRow(FrameworkElement row, Action done)
    {
        // Clicks on a row on its way out would run the command twice.
        row.IsHitTestVisible = false;

        var fade = new DoubleAnimation(0, QuickDuration) { EasingFunction = EaseIn };
        var close = new DoubleAnimation(row.ActualHeight, 0, QuickDuration) { EasingFunction = EaseIn, BeginTime = QuickDuration.TimeSpan / 2 };
        close.Completed += (_, _) => done();

        row.BeginAnimation(UIElement.OpacityProperty, fade);
        row.BeginAnimation(FrameworkElement.HeightProperty, close);
    }

    /// <summary>Fades the list out, then runs <paramref name="done"/>; the list shows again when its items change.</summary>
    private static void FadeOutList(ItemsControl list, Action done)
    {
        var items = (INotifyCollectionChanged)list.Items;
        var fallback = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        void Show()
        {
            items.CollectionChanged -= OnItemsChanged;
            fallback.Stop();
            list.BeginAnimation(UIElement.OpacityProperty, null);
        }

        void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs args) => Show();

        // Shown again even if the items never change, e.g. when the command failed.
        fallback.Tick += (_, _) => Show();

        var fade = new DoubleAnimation(0, QuickDuration) { EasingFunction = EaseIn };
        fade.Completed += (_, _) =>
        {
            items.CollectionChanged += OnItemsChanged;
            fallback.Start();
            done();
        };

        list.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
