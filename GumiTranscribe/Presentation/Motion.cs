using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GumiTranscribe.Presentation;

/// <summary>
/// Short fades and pops for state changes, and hover fades. When <see cref="IsEnabled"/> says no, each shows its
/// end state at once.
/// </summary>
public static class Motion
{
    private static readonly Duration EnterDuration = TimeSpan.FromMilliseconds(160);
    private static readonly Duration ExitDuration = TimeSpan.FromMilliseconds(110);

    private static readonly Duration SlideDuration = TimeSpan.FromMilliseconds(220);

    /// <summary>How far a page or list row travels as it comes in, in pixels.</summary>
    private const double SlideDistance = 8;

    /// <summary>How small an element starts when it pops in, as a share of its size.</summary>
    private const double PopScale = 0.92;

    private static readonly IEasingFunction EaseOut = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction EaseIn = Freeze(new CubicEase { EasingMode = EasingMode.EaseIn });

    private static readonly Duration HoverInDuration = TimeSpan.FromMilliseconds(100);
    private static readonly Duration HoverOutDuration = TimeSpan.FromMilliseconds(200);

    /// <summary>Whether to animate, asked each time something would. The app's Animations setting.</summary>
    public static Func<bool> IsEnabled { get; set; } = () => true;

    private static bool IsOn => IsEnabled();

    /// <summary>
    /// On a template's hover layer, drawn in the hover colors: it fades in over the resting look while the
    /// pointer is over the control. Opacity is animated rather than the brush, so the brushes stay theme resources.
    /// </summary>
    public static readonly DependencyProperty HoverFadeProperty = DependencyProperty.RegisterAttached(
        "HoverFade", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnHoverFadeChanged));

    public static bool GetHoverFade(DependencyObject element) => (bool)element.GetValue(HoverFadeProperty);

    public static void SetHoverFade(DependencyObject element, bool value) => element.SetValue(HoverFadeProperty, value);

    private static void OnHoverFadeChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement layer || !(bool)e.NewValue)
        {
            return;
        }

        layer.Opacity = 0;

        // The control is only known once the template is applied, and then never changes.
        layer.Loaded += (_, _) =>
        {
            if (layer.TemplatedParent is not UIElement control || (bool)control.GetValue(HoverHookedProperty))
            {
                return;
            }

            // A layer can load again, e.g. when its tab is shown again, but the control is hooked up once.
            control.SetValue(HoverHookedProperty, true);
            control.MouseEnter += (_, _) => FadeTo(layer, 1, HoverInDuration, EaseOut);
            control.MouseLeave += (_, _) => FadeTo(layer, 0, HoverOutDuration, EaseOut);
        };
    }

    private static readonly DependencyProperty HoverHookedProperty = DependencyProperty.RegisterAttached(
        "HoverHooked", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    private static void FadeTo(UIElement target, double opacity, Duration duration, IEasingFunction easing)
    {
        if (IsOn)
        {
            target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, duration) { EasingFunction = easing });
        }
        else
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = opacity;
        }
    }

    /// <summary>Fades the element in each time it becomes visible, e.g. one of several panels that swap.</summary>
    public static readonly DependencyProperty FadeInProperty = DependencyProperty.RegisterAttached(
        "FadeIn", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnFadeInChanged));

    public static bool GetFadeIn(DependencyObject element) => (bool)element.GetValue(FadeInProperty);

    public static void SetFadeIn(DependencyObject element, bool value) => element.SetValue(FadeInProperty, value);

    private static void OnFadeInChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not UIElement target)
        {
            return;
        }

        target.IsVisibleChanged -= OnFadeInVisibleChanged;

        if ((bool)e.NewValue)
        {
            target.IsVisibleChanged += OnFadeInVisibleChanged;
        }
    }

    private static void OnFadeInVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is UIElement target && (bool)e.NewValue && IsOn)
        {
            target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, EnterDuration) { EasingFunction = EaseOut });
        }
    }

    /// <summary>
    /// Fades the element in while it drops into place, once it loads. For a list row that just arrived: bind it
    /// to whether the row is new. Each data item slides in only once, even when the list redraws its rows.
    /// </summary>
    public static readonly DependencyProperty SlideInProperty = DependencyProperty.RegisterAttached(
        "SlideIn", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnSlideInChanged));

    public static bool GetSlideIn(DependencyObject element) => (bool)element.GetValue(SlideInProperty);

    public static void SetSlideIn(DependencyObject element, bool value) => element.SetValue(SlideInProperty, value);

    private static readonly ConditionalWeakTable<object, object> _slidIn = [];

    private static void OnSlideInChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement target)
        {
            return;
        }

        target.Loaded -= OnSlideInLoaded;

        if ((bool)e.NewValue)
        {
            target.Loaded += OnSlideInLoaded;

            if (target.IsLoaded)
            {
                SlideInOnce(target);
            }
        }
    }

    private static void OnSlideInLoaded(object sender, RoutedEventArgs e) => SlideInOnce((FrameworkElement)sender);

    private static void SlideInOnce(FrameworkElement target)
    {
        target.Loaded -= OnSlideInLoaded;

        if (target.DataContext is { } item && !_slidIn.TryAdd(item, item))
        {
            return;
        }

        Slide(target, -SlideDistance);
    }

    /// <summary>
    /// On a TabControl: the selected page fades in while rising into place each time the selection changes.
    /// Its template must name the page's host PART_SelectedContentHost.
    /// </summary>
    public static readonly DependencyProperty PageTransitionProperty = DependencyProperty.RegisterAttached(
        "PageTransition", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnPageTransitionChanged));

    public static bool GetPageTransition(DependencyObject element) => (bool)element.GetValue(PageTransitionProperty);

    public static void SetPageTransition(DependencyObject element, bool value) => element.SetValue(PageTransitionProperty, value);

    private static void OnPageTransitionChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TabControl tabs)
        {
            return;
        }

        tabs.SelectionChanged -= OnPageSelected;

        if ((bool)e.NewValue)
        {
            tabs.SelectionChanged += OnPageSelected;
        }
    }

    private static void OnPageSelected(object sender, SelectionChangedEventArgs e)
    {
        // Lists and combo boxes on the page raise the same event, and it bubbles up to here.
        if (e.OriginalSource != sender || sender is not TabControl tabs || !tabs.IsLoaded)
        {
            return;
        }

        if (tabs.Template.FindName("PART_SelectedContentHost", tabs) is FrameworkElement host)
        {
            Slide(host, SlideDistance);
        }
    }

    /// <summary>Fades the element in while it moves into place from <paramref name="offset"/> pixels below.</summary>
    private static void Slide(FrameworkElement target, double offset)
    {
        if (!IsOn)
        {
            return;
        }

        if (target.RenderTransform is not TranslateTransform { IsFrozen: false } move)
        {
            move = new TranslateTransform();
            target.RenderTransform = move;
        }

        target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, SlideDuration) { EasingFunction = EaseOut });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(offset, 0, SlideDuration) { EasingFunction = EaseOut });
    }

    /// <summary>Fades the element in while it grows from slightly smaller, anchored at its bottom edge.</summary>
    public static void PopIn(FrameworkElement target)
    {
        NextPop(target);
        var scale = ScaleOf(target);

        if (!IsOn)
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            target.Opacity = 1;
            scale.ScaleX = scale.ScaleY = 1;
            return;
        }

        target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, EnterDuration) { EasingFunction = EaseOut });
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(PopScale, 1, EnterDuration) { EasingFunction = EaseOut });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(PopScale, 1, EnterDuration) { EasingFunction = EaseOut });
    }

    /// <summary>
    /// The reverse of <see cref="PopIn"/>; <paramref name="done"/> runs when it ends. A later <see cref="PopIn"/>
    /// cancels it, and <paramref name="done"/> then never runs.
    /// </summary>
    public static void PopOut(FrameworkElement target, Action done)
    {
        var pop = NextPop(target);

        if (!IsOn)
        {
            done();
            return;
        }

        var scale = ScaleOf(target);
        var fade = new DoubleAnimation(0, ExitDuration) { EasingFunction = EaseIn };
        var shrink = new DoubleAnimation(PopScale, ExitDuration) { EasingFunction = EaseIn };

        // A PopIn in the meantime moved the count on, so the element stays shown.
        fade.Completed += (_, _) =>
        {
            if ((int)target.GetValue(PopCountProperty) == pop)
            {
                done();
            }
        };

        target.BeginAnimation(UIElement.OpacityProperty, fade);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
    }

    /// <summary>Counts each pop in or out, so a pop out that was overtaken can tell.</summary>
    private static readonly DependencyProperty PopCountProperty = DependencyProperty.RegisterAttached(
        "PopCount", typeof(int), typeof(Motion), new PropertyMetadata(0));

    private static int NextPop(DependencyObject target)
    {
        var count = (int)target.GetValue(PopCountProperty) + 1;
        target.SetValue(PopCountProperty, count);
        return count;
    }

    private static ScaleTransform ScaleOf(FrameworkElement target)
    {
        if (target.RenderTransform is ScaleTransform { IsFrozen: false } scale)
        {
            return scale;
        }

        scale = new ScaleTransform();
        target.RenderTransformOrigin = new Point(0.5, 1);
        target.RenderTransform = scale;
        return scale;
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
