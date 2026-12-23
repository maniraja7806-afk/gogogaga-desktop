using System.Windows;
using System.Windows.Media;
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
    public const int ExpandDurationMs = 280;
    public const int CollapseDurationMs = 260;
    public const int HoverExitGraceMs = 340;

    private int _transitionVersion;
    private Storyboard? _activeStoryboard;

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
        bool isMinimalCollapsed,
        FrameworkElement? shellElement = null,
        TranslateTransform? shellTranslate = null,
        ScaleTransform? compactScale = null,
        ScaleTransform? expandedScale = null)
    {
        _transitionVersion++;
        StopActiveStoryboard(window, compactView, expandedView, minimalBarView, shellElement, shellTranslate, compactScale, expandedScale);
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

        if (shellElement != null)
        {
            shellElement.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
            shellElement.VerticalAlignment = System.Windows.VerticalAlignment.Stretch;
            shellElement.Width = double.NaN;
            shellElement.Height = double.NaN;
        }
        if (shellTranslate != null)
        {
            shellTranslate.X = 0;
            shellTranslate.Y = 0;
        }
        if (compactScale != null)
        {
            compactScale.ScaleX = 1.0;
            compactScale.ScaleY = 1.0;
        }
        if (expandedScale != null)
        {
            expandedScale.ScaleX = 1.0;
            expandedScale.ScaleY = 1.0;
        }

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
        StopActiveStoryboard(window, compactView, expandedView, minimalBarView, null, null, null, null);
        State = expand ? IslandTransitionState.Expanding : IslandTransitionState.Collapsing;

        int durationMs = overrideDurationMs ?? (expand ? ExpandDurationMs : CollapseDurationMs);
        var duration = TimeSpan.FromMilliseconds(Math.Max(1, durationMs));
        var coordinatedEase = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var sb = new Storyboard { FillBehavior = FillBehavior.HoldEnd };
        Timeline.SetDesiredFrameRate(sb, 120);

        AddAnimation(sb, window, new PropertyPath(FrameworkElement.WidthProperty), targetWidth, duration, coordinatedEase);
        AddAnimation(sb, window, new PropertyPath(FrameworkElement.HeightProperty), targetHeight, duration, coordinatedEase);
        AddAnimation(sb, window, new PropertyPath(Window.LeftProperty), targetLeft, duration, coordinatedEase);
        AddAnimation(sb, window, new PropertyPath(Window.TopProperty), targetTop, duration, coordinatedEase);

        if (cornerRadiusProperty != null)
            AddAnimation(sb, window, new PropertyPath(cornerRadiusProperty), targetCornerRadius, duration, coordinatedEase);

        ConfigureContentCrossfade(sb, compactView, expandedView, minimalBarView, null, null, expand, isMinimalCollapsed, durationMs, coordinatedEase);

        CompleteAndRunStoryboard(sb, version, expand, compactView, expandedView, minimalBarView, isMinimalCollapsed, null, null, null, null);
    }

    public void AnimateShellMorph(
        Window window,
        DependencyProperty? cornerRadiusProperty,
        FrameworkElement shellElement,
        TranslateTransform shellTranslate,
        double targetShellWidth,
        double targetShellHeight,
        double targetTranslateX,
        double targetCornerRadius,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        ScaleTransform compactScale,
        ScaleTransform expandedScale,
        bool expand,
        bool isMinimalCollapsed,
        int? overrideDurationMs = null)
    {
        int version = ++_transitionVersion;
        StopActiveStoryboard(window, compactView, expandedView, minimalBarView, shellElement, shellTranslate, compactScale, expandedScale);
        State = expand ? IslandTransitionState.Expanding : IslandTransitionState.Collapsing;

        int durationMs = overrideDurationMs ?? (expand ? ExpandDurationMs : CollapseDurationMs);
        var duration = TimeSpan.FromMilliseconds(Math.Max(1, durationMs));
        // Single unified EaseInOut curve ensures Width, Height, Position, Radius, and Content morph simultaneously
        var coordinatedEase = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var sb = new Storyboard { FillBehavior = FillBehavior.HoldEnd };
        Timeline.SetDesiredFrameRate(sb, 120);

        AddAnimation(sb, shellElement, new PropertyPath(FrameworkElement.WidthProperty), targetShellWidth, duration, coordinatedEase);
        AddAnimation(sb, shellElement, new PropertyPath(FrameworkElement.HeightProperty), targetShellHeight, duration, coordinatedEase);
        AddAnimation(sb, shellTranslate, new PropertyPath(TranslateTransform.XProperty), targetTranslateX, duration, coordinatedEase);

        if (cornerRadiusProperty != null)
            AddAnimation(sb, window, new PropertyPath(cornerRadiusProperty), targetCornerRadius, duration, coordinatedEase);

        ConfigureContentCrossfade(sb, compactView, expandedView, minimalBarView, compactScale, expandedScale, expand, isMinimalCollapsed, durationMs, coordinatedEase);

        CompleteAndRunStoryboard(sb, version, expand, compactView, expandedView, minimalBarView, isMinimalCollapsed, shellElement, shellTranslate, compactScale, expandedScale);
    }

    private void ConfigureContentCrossfade(
        Storyboard sb,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        ScaleTransform? compactScale,
        ScaleTransform? expandedScale,
        bool expand,
        bool isMinimalCollapsed,
        int durationMs,
        IEasingFunction coordinatedEase)
    {
        if (expand)
        {
            minimalBarView.Visibility = Visibility.Collapsed;
            expandedView.Visibility = Visibility.Visible;
            expandedView.IsHitTestVisible = true;
            compactView.IsHitTestVisible = false;

            if (compactView.Visibility == Visibility.Visible)
            {
                AddAnimation(sb, compactView, new PropertyPath(UIElement.OpacityProperty), 0.0,
                    TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.42)), coordinatedEase);
                if (compactScale != null)
                {
                    AddAnimation(sb, compactScale, new PropertyPath(ScaleTransform.ScaleXProperty), 0.90,
                        TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.45)), coordinatedEase);
                    AddAnimation(sb, compactScale, new PropertyPath(ScaleTransform.ScaleYProperty), 0.90,
                        TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.45)), coordinatedEase);
                }
            }

            if (expandedScale != null)
            {
                AddAnimation(sb, expandedScale, new PropertyPath(ScaleTransform.ScaleXProperty), 1.0,
                    TimeSpan.FromMilliseconds(durationMs), coordinatedEase);
                AddAnimation(sb, expandedScale, new PropertyPath(ScaleTransform.ScaleYProperty), 1.0,
                    TimeSpan.FromMilliseconds(durationMs), coordinatedEase);
            }

            AddAnimation(sb, expandedView, new PropertyPath(UIElement.OpacityProperty), 1.0,
                TimeSpan.FromMilliseconds(Math.Max(80, durationMs - 30)), coordinatedEase,
                beginTime: TimeSpan.FromMilliseconds(Math.Min(35, durationMs * 0.12)));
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
                AddAnimation(sb, expandedView, new PropertyPath(UIElement.OpacityProperty), 0.0,
                    TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.55)), coordinatedEase);
                if (expandedScale != null)
                {
                    AddAnimation(sb, expandedScale, new PropertyPath(ScaleTransform.ScaleXProperty), 0.86,
                        TimeSpan.FromMilliseconds(durationMs), coordinatedEase);
                    AddAnimation(sb, expandedScale, new PropertyPath(ScaleTransform.ScaleYProperty), 0.86,
                        TimeSpan.FromMilliseconds(durationMs), coordinatedEase);
                }
            }

            double compactTargetOpacity = isMinimalCollapsed ? 0.88 : 1.0;
            int delayMs = (int)Math.Round(durationMs * 0.30);
            int fadeInMs = Math.Max(60, durationMs - delayMs);
            AddAnimation(sb, targetCompact, new PropertyPath(UIElement.OpacityProperty), compactTargetOpacity,
                TimeSpan.FromMilliseconds(fadeInMs), coordinatedEase, beginTime: TimeSpan.FromMilliseconds(delayMs));

            if (!isMinimalCollapsed && compactScale != null)
            {
                AddAnimation(sb, compactScale, new PropertyPath(ScaleTransform.ScaleXProperty), 1.0,
                    TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.72)), coordinatedEase,
                    beginTime: TimeSpan.FromMilliseconds(Math.Round(durationMs * 0.28)));
                AddAnimation(sb, compactScale, new PropertyPath(ScaleTransform.ScaleYProperty), 1.0,
                    TimeSpan.FromMilliseconds(Math.Max(60, durationMs * 0.72)), coordinatedEase,
                    beginTime: TimeSpan.FromMilliseconds(Math.Round(durationMs * 0.28)));
            }
        }
    }

    private void CompleteAndRunStoryboard(
        Storyboard sb,
        int version,
        bool expand,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        bool isMinimalCollapsed,
        FrameworkElement? shellElement,
        TranslateTransform? shellTranslate,
        ScaleTransform? compactScale,
        ScaleTransform? expandedScale)
    {
        sb.Completed += (_, _) =>
        {
            if (version != _transitionVersion) return;

            double compactOpacity = isMinimalCollapsed ? 0.88 : 1.0;
            if (expand)
            {
                compactView.Visibility = Visibility.Collapsed;
                expandedView.Opacity = 1.0;
                State = IslandTransitionState.Expanded;
            }
            else
            {
                expandedView.Visibility = Visibility.Collapsed;
                expandedView.Opacity = 0.0;
                var targetCompact = isMinimalCollapsed ? minimalBarView : compactView;
                targetCompact.Opacity = compactOpacity;
                State = IslandTransitionState.Collapsed;
            }

            if (ReferenceEquals(_activeStoryboard, sb))
                _activeStoryboard = null;

            sb.Stop();
            if (shellElement != null)
            {
                shellElement.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
                shellElement.VerticalAlignment = System.Windows.VerticalAlignment.Stretch;
                shellElement.Width = double.NaN;
                shellElement.Height = double.NaN;
            }
            if (shellTranslate != null) shellTranslate.X = 0;
            if (compactScale != null) { compactScale.ScaleX = 1.0; compactScale.ScaleY = 1.0; }
            if (expandedScale != null) { expandedScale.ScaleX = 1.0; expandedScale.ScaleY = 1.0; }

            TransitionCompleted?.Invoke(this, expand);
        };

        _activeStoryboard = sb;
        sb.Begin();
    }

    private void StopActiveStoryboard(
        Window window,
        UIElement compactView,
        UIElement expandedView,
        UIElement minimalBarView,
        FrameworkElement? shellElement,
        TranslateTransform? shellTranslate,
        ScaleTransform? compactScale,
        ScaleTransform? expandedScale)
    {
        if (_activeStoryboard == null) return;

        // Snapshot live animated values cleanly before stopping so mid-flight reversal is seamless
        double curW = shellElement?.Width ?? double.NaN;
        double curH = shellElement?.Height ?? double.NaN;
        double curX = shellTranslate?.X ?? 0;
        double curWinW = window.Width;
        double curWinH = window.Height;
        double curWinL = window.Left;
        double curWinT = window.Top;
        double curCompactOp = compactView.Opacity;
        double curExpandedOp = expandedView.Opacity;
        double curMinOp = minimalBarView.Opacity;
        double curCompSx = compactScale?.ScaleX ?? 1.0;
        double curCompSy = compactScale?.ScaleY ?? 1.0;
        double curExpSx = expandedScale?.ScaleX ?? 1.0;
        double curExpSy = expandedScale?.ScaleY ?? 1.0;

        _activeStoryboard.Stop();
        _activeStoryboard = null;

        if (shellElement != null && !double.IsNaN(curW) && curW > 0) shellElement.Width = curW;
        if (shellElement != null && !double.IsNaN(curH) && curH > 0) shellElement.Height = curH;
        if (shellTranslate != null) shellTranslate.X = curX;
        if (!double.IsNaN(curWinW) && curWinW > 0) window.Width = curWinW;
        if (!double.IsNaN(curWinH) && curWinH > 0) window.Height = curWinH;
        if (!double.IsNaN(curWinL)) window.Left = curWinL;
        if (!double.IsNaN(curWinT)) window.Top = curWinT;
        compactView.Opacity = curCompactOp;
        expandedView.Opacity = curExpandedOp;
        minimalBarView.Opacity = curMinOp;
        if (compactScale != null) { compactScale.ScaleX = curCompSx; compactScale.ScaleY = curCompSy; }
        if (expandedScale != null) { expandedScale.ScaleX = curExpSx; expandedScale.ScaleY = curExpSy; }
    }

    private static void AddAnimation(
        Storyboard sb,
        DependencyObject target,
        PropertyPath propertyPath,
        double to,
        TimeSpan duration,
        IEasingFunction ease,
        TimeSpan? beginTime = null)
    {
        var anim = new DoubleAnimation
        {
            To = to,
            Duration = duration,
            EasingFunction = ease,
            BeginTime = beginTime ?? TimeSpan.Zero
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, propertyPath);
        sb.Children.Add(anim);
    }
}
