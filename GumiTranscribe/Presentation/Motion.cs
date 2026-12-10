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
public static partial class Motion
{
    private static readonly Duration EnterDuration = TimeSpan.FromMilliseconds(160);
    private static readonly Duration ExitDuration = TimeSpan.FromMilliseconds(110);

    private static readonly Duration SlideDuration = TimeSpan.FromMilliseconds(220);

    /// <summary>How far a list row travels as it comes in, in pixels.</summary>
    private const double SlideDistance = 8;

    /// <summary>How small an element starts when it pops in, as a share of its size.</summary>
    private const double PopScale = 0.92;

    /// <summary>How long a quick change takes, such as a check popping in or a bubble resizing.</summary>
    internal static readonly Duration QuickDuration = TimeSpan.FromMilliseconds(180);

    internal static readonly IEasingFunction EaseOut = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction EaseIn = Freeze(new CubicEase { EasingMode = EasingMode.EaseIn });

    private static readonly Duration HoverInDuration = TimeSpan.FromMilliseconds(100);
    private static readonly Duration HoverOutDuration = TimeSpan.FromMilliseconds(200);

    /// <summary>Whether to animate, asked each time something would. The app's Animations setting.</summary>
    public static Func<bool> IsEnabled { get; set; } = () => true;

    internal static bool IsOn => IsEnabled();

    /// <summary>
    /// On a template's hover layer, drawn in the hover colors: it fades in over the resting look while the
    /// pointer is over the control. Opacity is animated rather than the brush, so the brushes stay theme resources.
    /// </summary>
    public static readonly DependencyProperty HoverFadeProperty = Attached<bool>("HoverFade", OnHoverFadeChanged);

    public static bool GetHoverFade(DependencyObject element) => (bool)element.GetValue(HoverFadeProperty);

    public static void SetHoverFade(DependencyObject element, bool value) => element.SetValue(HoverFadeProperty, value);

    private static void OnHoverFadeChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement layer || !(bool)e.NewValue)
        {
            return;
        }

        layer.Opacity = 0;
        layer.Loaded += OnHoverLayerLoaded;
    }

    /// <summary>The control is only known once the template is applied, so it is hooked up on the first load.</summary>
    private static void OnHoverLayerLoaded(object sender, RoutedEventArgs e)
    {
        var layer = (FrameworkElement)sender;
        layer.Loaded -= OnHoverLayerLoaded;

        if (layer.TemplatedParent is UIElement control)
        {
            control.MouseEnter += (_, _) => AnimateTo(layer, UIElement.OpacityProperty, 1, HoverInDuration, EaseOut);
            control.MouseLeave += (_, _) => AnimateTo(layer, UIElement.OpacityProperty, 0, HoverOutDuration, EaseOut);
        }
    }

    /// <summary>
    /// Animates <paramref name="property"/> to <paramref name="to"/>, or sets it at once when
    /// <paramref name="animate"/> is false or animations are off.
    /// </summary>
    internal static void AnimateTo(
        IAnimatable target, DependencyProperty property, double to, Duration duration, IEasingFunction? easing, bool animate = true)
    {
        if (animate && IsOn)
        {
            Start(target, property, new DoubleAnimation(to, duration) { EasingFunction = easing });
        }
        else
        {
            Set(target, property, to);
        }
    }

    /// <summary>Stops any animation of <paramref name="property"/> and sets it to <paramref name="value"/>.</summary>
    private static void Set(IAnimatable target, DependencyProperty property, double value)
    {
        target.BeginAnimation(property, null);
        ((DependencyObject)target).SetValue(property, value);
    }

    /// <summary>Fades the element in each time it becomes visible, e.g. one of several panels that swap.</summary>
    public static readonly DependencyProperty FadeInProperty = Attached<bool>("FadeIn", OnFadeInChanged);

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
            Start(target, UIElement.OpacityProperty, Appear(EnterDuration));
        }
    }

    /// <summary>
    /// Fades the element in while it drops into place, once it loads. For a list row that just arrived: bind it
    /// to whether the row is new. Each data item slides in only once, even when the list redraws its rows.
    /// </summary>
    public static readonly DependencyProperty SlideInProperty = Attached<bool>("SlideIn", OnSlideInChanged);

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

        if (!IsOn)
        {
            return;
        }

        // Drops into place from a little above.
        Start(target, UIElement.OpacityProperty, Appear(SlideDuration));
        Start(TranslateOf(target), TranslateTransform.YProperty, new DoubleAnimation(-SlideDistance, 0, SlideDuration) { EasingFunction = EaseOut });
    }

    /// <summary>
    /// On a TabControl: a pill beside the selected tab slides to the tab picked next, while the page itself
    /// switches at once. Its template must hold a "SelectionIndicator" of fixed height in a panel with the
    /// "TabStrip" of tabs, and the pill is centered on the selected tab's height.
    /// </summary>
    public static readonly DependencyProperty SlidingSelectionProperty = Attached<bool>("SlidingSelection", OnSlidingSelectionChanged);

    public static bool GetSlidingSelection(DependencyObject element) => (bool)element.GetValue(SlidingSelectionProperty);

    public static void SetSlidingSelection(DependencyObject element, bool value) => element.SetValue(SlidingSelectionProperty, value);

    private static void OnSlidingSelectionChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TabControl tabs || !(bool)e.NewValue)
        {
            return;
        }

        tabs.SelectionChanged += (_, args) =>
        {
            // Lists and combo boxes on the page raise the same event, and it bubbles up to here.
            if (args.OriginalSource == tabs)
            {
                MoveIndicator(tabs, animate: true);
            }
        };

        // Placed without sliding once the tabs are laid out, and again when their sizes change, e.g. with the language.
        tabs.Loaded += (_, _) =>
        {
            if (tabs.Template.FindName("TabStrip", tabs) is FrameworkElement strip)
            {
                strip.SizeChanged -= OnTabStripSizeChanged;
                strip.SizeChanged += OnTabStripSizeChanged;
            }

            MoveIndicator(tabs, animate: false);
        };
    }

    private static void OnTabStripSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement { TemplatedParent: TabControl tabs })
        {
            MoveIndicator(tabs, animate: false);
        }
    }

    private static void MoveIndicator(TabControl tabs, bool animate)
    {
        if (tabs.Template.FindName("SelectionIndicator", tabs) is not FrameworkElement indicator
            || tabs.Template.FindName("TabStrip", tabs) is not FrameworkElement strip
            || tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem) is not FrameworkElement tab
            || !tab.IsLoaded)
        {
            return;
        }

        var top = tab.TranslatePoint(new Point(0, 0), strip).Y + (tab.ActualHeight - indicator.Height) / 2;

        // The first placement never slides: there is nowhere to slide from.
        AnimateTo(TranslateOf(indicator), TranslateTransform.YProperty, top, SlideDuration, EaseOut,
            animate && indicator.Visibility == Visibility.Visible);

        indicator.Visibility = Visibility.Visible;
    }

    /// <summary>How far <see cref="IndentProperty"/> moves an element to the right, in pixels.</summary>
    private const double IndentDistance = 6;

    /// <summary>Moves the element a little to the right while true, e.g. the selected tab's name.</summary>
    public static readonly DependencyProperty IndentProperty = Attached<bool>("Indent", OnIndentChanged);

    public static bool GetIndent(DependencyObject element) => (bool)element.GetValue(IndentProperty);

    public static void SetIndent(DependencyObject element, bool value) => element.SetValue(IndentProperty, value);

    private static void OnIndentChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is FrameworkElement target)
        {
            // Already in place when first shown.
            AnimateTo(TranslateOf(target), TranslateTransform.XProperty, (bool)e.NewValue ? IndentDistance : 0, SlideDuration, EaseOut,
                target.IsLoaded);
        }
    }

    /// <summary>Fades the element in while it grows from slightly smaller, anchored at its bottom edge.</summary>
    public static void PopIn(FrameworkElement target)
    {
        NextPop(target);
        var scale = ScaleOf(target, BottomCenter);

        if (!IsOn)
        {
            Set(target, UIElement.OpacityProperty, 1);
            Set(scale, ScaleTransform.ScaleXProperty, 1);
            Set(scale, ScaleTransform.ScaleYProperty, 1);
            return;
        }

        Start(target, UIElement.OpacityProperty, Appear(EnterDuration));
        StartScale(scale, new DoubleAnimation(PopScale, 1, EnterDuration) { EasingFunction = EaseOut });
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

        var scale = ScaleOf(target, BottomCenter);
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

        Start(target, UIElement.OpacityProperty, fade);
        StartScale(scale, shrink);
    }

    /// <summary>Counts each pop in or out, so a pop out that was overtaken can tell.</summary>
    private static readonly DependencyProperty PopCountProperty = Attached<int>("PopCount");

    private static int NextPop(DependencyObject target)
    {
        var count = (int)target.GetValue(PopCountProperty) + 1;
        target.SetValue(PopCountProperty, count);
        return count;
    }

    private static readonly Point BottomCenter = new(0.5, 1);

    /// <summary>The element's scale, which it is given if it has none, growing and shrinking about <paramref name="origin"/>.</summary>
    private static ScaleTransform ScaleOf(FrameworkElement target, Point origin)
    {
        target.RenderTransformOrigin = origin;

        if (target.RenderTransform is not ScaleTransform { IsFrozen: false } scale)
        {
            scale = new ScaleTransform();
            target.RenderTransform = scale;
        }

        return scale;
    }

    /// <summary>The element's offset, which it is given if it has none.</summary>
    private static TranslateTransform TranslateOf(FrameworkElement target)
    {
        if (target.RenderTransform is not TranslateTransform { IsFrozen: false } move)
        {
            move = new TranslateTransform();
            target.RenderTransform = move;
        }

        return move;
    }

    /// <summary>The animation last started on each property, so one that was replaced can tell.</summary>
    private static readonly ConditionalWeakTable<IAnimatable, Dictionary<DependencyProperty, AnimationTimeline>> _latest = [];

    /// <summary>
    /// Starts <paramref name="animation"/> on <paramref name="property"/>. When it ends, the property keeps its end
    /// value without it: WPF draws text under an animation, even one held at its end, softer and blurrier, so a
    /// held fade or scale would blur the text for good.
    /// </summary>
    internal static void Start(IAnimatable target, DependencyProperty property, AnimationTimeline animation)
    {
        var latest = _latest.GetOrCreateValue(target);
        latest[property] = animation;

        animation.Completed += (_, _) =>
        {
            if (latest.TryGetValue(property, out var current) && current == animation)
            {
                var element = (DependencyObject)target;
                var end = element.GetValue(property);
                latest.Remove(property);
                target.BeginAnimation(property, null);
                element.SetValue(property, end);
            }
        };

        target.BeginAnimation(property, animation);
    }

    /// <summary>Starts <paramref name="animation"/> on both axes of <paramref name="scale"/>.</summary>
    private static void StartScale(ScaleTransform scale, DoubleAnimation animation)
    {
        Start(scale, ScaleTransform.ScaleXProperty, animation);
        Start(scale, ScaleTransform.ScaleYProperty, animation.Clone());
    }

    /// <summary>A fade in from clear, easing out.</summary>
    private static DoubleAnimation Appear(Duration duration) => new(0, 1, duration) { EasingFunction = EaseOut };

    /// <summary>Registers an attached property of Motion, with <paramref name="changed"/> to call when it changes.</summary>
    private static DependencyProperty Attached<T>(string name, PropertyChangedCallback? changed = null) =>
        DependencyProperty.RegisterAttached(name, typeof(T), typeof(Motion), new PropertyMetadata(default(T), changed));

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
