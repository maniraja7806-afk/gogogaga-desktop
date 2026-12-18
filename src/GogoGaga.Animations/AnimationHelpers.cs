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
}
