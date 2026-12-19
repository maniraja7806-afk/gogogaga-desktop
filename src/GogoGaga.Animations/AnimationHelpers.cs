using System.Windows;
using System.Windows.Media.Animation;

namespace GogoGaga.Animations;

public static class AnimationHelpers
{
    public static void AnimateProperty(
        DependencyObject target,
        DependencyProperty property,
        double toValue,
        int durationMs = 240,
        IEasingFunction? easing = null)
    {
        var anim = new DoubleAnimation
        {
            To = toValue,
            Duration = TimeSpan.FromMilliseconds(Math.Max(1, durationMs)),
            EasingFunction = easing ?? new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        if (target is UIElement ui)
        {
            ui.BeginAnimation(property, anim, HandoffBehavior.SnapshotAndReplace);
        }
        else if (target is FrameworkElement fe)
        {
            fe.BeginAnimation(property, anim, HandoffBehavior.SnapshotAndReplace);
        }
        else if (target is Animatable animatable)
        {
            animatable.BeginAnimation(property, anim, HandoffBehavior.SnapshotAndReplace);
        }
    }

    public static void AnimatePageEntrance(UIElement? element, int durationMs = 175)
    {
        if (element == null) return;
        var translate = element.RenderTransform as System.Windows.Media.TranslateTransform;
        if (translate == null)
        {
            translate = new System.Windows.Media.TranslateTransform();
            element.RenderTransform = translate;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        element.Opacity = 0.0;
        translate.Y = 7.0;

        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = ease
        }, HandoffBehavior.SnapshotAndReplace);

        translate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation
        {
            From = 7.0,
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = ease
        }, HandoffBehavior.SnapshotAndReplace);
    }
}
