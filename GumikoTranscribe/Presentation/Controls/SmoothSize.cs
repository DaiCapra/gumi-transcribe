using System.Windows;
using System.Windows.Controls;

namespace GumikoTranscribe.Presentation.Controls;

/// <summary>
/// Grows and shrinks smoothly to fit its child, instead of jumping, e.g. a bubble whose text gets longer.
/// While it is smaller than the child, the child is centered across and kept to the bottom, and its edges clipped.
/// </summary>
public sealed class SmoothSize : Decorator
{
    private static readonly DependencyProperty ShownWidthProperty = DependencyProperty.Register(
        nameof(ShownWidth), typeof(double), typeof(SmoothSize),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private static readonly DependencyProperty ShownHeightProperty = DependencyProperty.Register(
        nameof(ShownHeight), typeof(double), typeof(SmoothSize),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private Size _target = new(double.NaN, double.NaN);

    public SmoothSize()
    {
        ClipToBounds = true;

        // Shown again, it starts at its new size rather than growing from the old one.
        IsVisibleChanged += (_, _) => _target = new Size(double.NaN, double.NaN);
    }

    private double ShownWidth => (double)GetValue(ShownWidthProperty);

    private double ShownHeight => (double)GetValue(ShownHeightProperty);

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is null)
        {
            return default;
        }

        Child.Measure(constraint);
        var size = Child.DesiredSize;

        if (size != _target)
        {
            var glide = !double.IsNaN(_target.Width) && IsVisible;
            _target = size;

            Motion.AnimateTo(this, ShownWidthProperty, size.Width, Motion.QuickDuration, Motion.EaseOut, glide);
            Motion.AnimateTo(this, ShownHeightProperty, size.Height, Motion.QuickDuration, Motion.EaseOut, glide);
        }

        return new Size(Math.Min(ShownWidth, constraint.Width), Math.Min(ShownHeight, constraint.Height));
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is not null)
        {
            // Never smaller than the space given, so a child that stretches, such as a row of bars, still does.
            var width = Math.Max(Child.DesiredSize.Width, arrangeSize.Width);
            var height = Math.Max(Child.DesiredSize.Height, arrangeSize.Height);

            Child.Arrange(new Rect((arrangeSize.Width - width) / 2, arrangeSize.Height - height, width, height));
        }

        return arrangeSize;
    }
}
