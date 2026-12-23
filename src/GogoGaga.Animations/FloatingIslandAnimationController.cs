using System.Windows;
using System.Windows.Media.Animation;

namespace GogoGaga.Animations;

public enum IslandTransitionState
{
    Collapsed = 0,
    Expanding = 1,
    Expanded = 2,
    Collapsing = 3
}

public sealed class FloatingIslandAnimationController
{
    public const int ExpandDurationMs = 300;
    public const int CollapseDurationMs = 500;
    public const int HoverExitGraceMs = 340;

    private int _transitionVersion;

    public IslandTransitionState State { get; private set; } = IslandTransitionState.Collapsed;
    public event EventHandler<bool>? TransitionCompleted;

    public void SnapToState(
        Window window,
        DependencyProperty? cornerRadiusProperty,
        double targetWidth,
        double targetHeight,
        double targetLeft,
        double targetTop,
        double targetCornerRadius,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        bool isExpanded,
        bool isMinimalCollapsed)
    {
        _transitionVersion++;
        State = isExpanded ? IslandTransitionState.Expanded : IslandTransitionState.Collapsed;

        window.BeginAnimation(FrameworkElement.WidthProperty, null);
        window.BeginAnimation(FrameworkElement.HeightProperty, null);
        window.BeginAnimation(Window.LeftProperty, null);
        window.BeginAnimation(Window.TopProperty, null);
        window.Width = targetWidth;
        window.Height = targetHeight;
        window.Left = targetLeft;
        window.Top = targetTop;

        if (cornerRadiusProperty != null)
        {
            window.BeginAnimation(cornerRadiusProperty, null);
            window.SetValue(cornerRadiusProperty, targetCornerRadius);
        }

        compactView.BeginAnimation(UIElement.OpacityProperty, null);
        expandedView.BeginAnimation(UIElement.OpacityProperty, null);
        minimalBarView.BeginAnimation(UIElement.OpacityProperty, null);

        if (isExpanded)
        {
            minimalBarView.Visibility = Visibility.Collapsed;
            compactView.Visibility = Visibility.Collapsed;
            expandedView.Visibility = Visibility.Visible;
            expandedView.Opacity = 1.0;
            expandedView.IsHitTestVisible = true;
            compactView.Opacity = 0.0;
        }
        else if (isMinimalCollapsed)
        {
            expandedView.Visibility = Visibility.Collapsed;
            compactView.Visibility = Visibility.Collapsed;
            minimalBarView.Visibility = Visibility.Visible;
            minimalBarView.Opacity = 0.88;
        }
        else
        {
            expandedView.Visibility = Visibility.Collapsed;
            minimalBarView.Visibility = Visibility.Collapsed;
            compactView.Visibility = Visibility.Visible;
            compactView.Opacity = 1.0;
            compactView.IsHitTestVisible = true;
        }

        TransitionCompleted?.Invoke(this, isExpanded);
    }

    public void AnimateTransition(
        Window window,
        DependencyProperty? cornerRadiusProperty,
        double targetWidth,
        double targetHeight,
        double targetLeft,
        double targetTop,
        double targetCornerRadius,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        bool expand,
        bool isMinimalCollapsed,
        int? overrideDurationMs = null,
        bool reducedMotion = false)
    {
        if (reducedMotion)
        {
            SnapToState(window, cornerRadiusProperty, targetWidth, targetHeight, targetLeft, targetTop, targetCornerRadius,
                compactView, expandedView, minimalBarView, expand, isMinimalCollapsed);
            return;
        }

        int version = ++_transitionVersion;
        State = expand ? IslandTransitionState.Expanding : IslandTransitionState.Collapsing;

        int durationMs = overrideDurationMs ?? (expand ? ExpandDurationMs : CollapseDurationMs);
        IEasingFunction geometryEase = expand
            ? new CubicEase { EasingMode = EasingMode.EaseOut }
            : new CubicEase { EasingMode = EasingMode.EaseIn };

        AnimationHelpers.AnimateProperty(window, FrameworkElement.WidthProperty, targetWidth, durationMs, geometryEase);
        AnimationHelpers.AnimateProperty(window, FrameworkElement.HeightProperty, targetHeight, durationMs, geometryEase);
        AnimationHelpers.AnimateProperty(window, Window.LeftProperty, targetLeft, durationMs, geometryEase);
        AnimationHelpers.AnimateProperty(window, Window.TopProperty, targetTop, durationMs, geometryEase);

        if (cornerRadiusProperty != null)
        {
            AnimationHelpers.AnimateProperty(window, cornerRadiusProperty, targetCornerRadius, durationMs, geometryEase);
        }

        if (expand)
        {
            minimalBarView.Visibility = Visibility.Collapsed;
            expandedView.Visibility = Visibility.Visible;
            expandedView.IsHitTestVisible = true;
            compactView.IsHitTestVisible = false;

            if (compactView.Visibility == Visibility.Visible)
            {
                var fadeOutCompact = CreateFadeAnimation(0.0, 140, new CubicEase { EasingMode = EasingMode.EaseOut });
                compactView.BeginAnimation(UIElement.OpacityProperty, fadeOutCompact, HandoffBehavior.SnapshotAndReplace);
            }

            var fadeInExpanded = CreateFadeAnimation(1.0, Math.Max(180, durationMs - 40), new CubicEase { EasingMode = EasingMode.EaseOut });
            fadeInExpanded.Completed += (_, _) =>
            {
                if (version != _transitionVersion) return;
                compactView.Visibility = Visibility.Collapsed;
                expandedView.Opacity = 1.0;
                State = IslandTransitionState.Expanded;
                TransitionCompleted?.Invoke(this, true);
            };
            expandedView.BeginAnimation(UIElement.OpacityProperty, fadeInExpanded, HandoffBehavior.SnapshotAndReplace);
        }
        else
        {
            expandedView.IsHitTestVisible = false;
            var targetCompact = isMinimalCollapsed ? minimalBarView : compactView;
            var hiddenCompact = isMinimalCollapsed ? compactView : minimalBarView;
            hiddenCompact.Visibility = Visibility.Collapsed;

            targetCompact.Visibility = Visibility.Visible;
            targetCompact.IsHitTestVisible = true;

            if (expandedView.Visibility == Visibility.Visible)
            {
                var fadeOutExpanded = CreateFadeAnimation(0.0, (int)Math.Round(durationMs * 0.45), new CubicEase { EasingMode = EasingMode.EaseIn });
                expandedView.BeginAnimation(UIElement.OpacityProperty, fadeOutExpanded, HandoffBehavior.SnapshotAndReplace);
            }

            double compactTargetOpacity = isMinimalCollapsed ? 0.88 : 1.0;
            var fadeInCompact = CreateFadeAnimation(compactTargetOpacity, durationMs, new CubicEase { EasingMode = EasingMode.EaseInOut });
            fadeInCompact.Completed += (_, _) =>
            {
                if (version != _transitionVersion) return;
                expandedView.Visibility = Visibility.Collapsed;
                expandedView.Opacity = 0.0;
                targetCompact.Opacity = compactTargetOpacity;
                State = IslandTransitionState.Collapsed;
                TransitionCompleted?.Invoke(this, false);
            };
            targetCompact.BeginAnimation(UIElement.OpacityProperty, fadeInCompact, HandoffBehavior.SnapshotAndReplace);
        }
    }

    private static DoubleAnimation CreateFadeAnimation(double to, int durationMs, IEasingFunction easing)
    {
        return new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(Math.Max(1, durationMs)),
            EasingFunction = easing
        };
    }
}
