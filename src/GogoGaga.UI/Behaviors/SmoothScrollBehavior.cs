using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GogoGaga.UI.Behaviors;

/// <summary>
/// Provides frame-rate-independent damped smooth inertia scrolling synchronized to CompositionTarget.Rendering (60/120/144 Hz).
/// </summary>
public static class SmoothScrollBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(SmoothScrollBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty DampingSpeedProperty =
        DependencyProperty.RegisterAttached(
            "DampingSpeed",
            typeof(double),
            typeof(SmoothScrollBehavior),
            new PropertyMetadata(12.5));

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(ScrollInertiaState),
            typeof(SmoothScrollBehavior),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static double GetDampingSpeed(DependencyObject obj) => (double)obj.GetValue(DampingSpeedProperty);
    public static void SetDampingSpeed(DependencyObject obj, double value) => obj.SetValue(DampingSpeedProperty, value);

    public static double StepExponentialInertia(double currentOffset, double targetOffset, double dtSeconds, double dampingSpeed = 12.5)
    {
        double dt = Math.Clamp(dtSeconds, 0.001, 0.05);
        double alpha = 1.0 - Math.Exp(-Math.Clamp(dampingSpeed, 4.0, 30.0) * dt);
        double next = currentOffset + (targetOffset - currentOffset) * alpha;
        return Math.Abs(targetOffset - next) < 0.2 ? targetOffset : next;
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer sv) return;

        if (e.NewValue is true)
        {
            if (sv.Name is "PART_ContentHost" or "DropDownScrollViewer")
                return;

            sv.PanningMode = sv.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled
                ? PanningMode.Both
                : PanningMode.VerticalOnly;
            sv.PanningDeceleration = 0.0018;
            sv.CanContentScroll = false;

            var state = new ScrollInertiaState(sv);
            sv.SetValue(StateProperty, state);
            sv.PreviewMouseWheel += OnPreviewMouseWheel;
            sv.ScrollChanged += OnScrollChanged;
            sv.Unloaded += OnUnloaded;
        }
        else if (sv.GetValue(StateProperty) is ScrollInertiaState existing)
        {
            existing.Detach();
            sv.PreviewMouseWheel -= OnPreviewMouseWheel;
            sv.ScrollChanged -= OnScrollChanged;
            sv.Unloaded -= OnUnloaded;
            sv.ClearValue(StateProperty);
        }
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer sv || sv.ScrollableHeight <= 0.5) return;
        if (sv.GetValue(StateProperty) is not ScrollInertiaState state) return;

        // Allow inner child ScrollViewer (if nested & scrollable in that direction) to handle first
        if (e.OriginalSource is DependencyObject src && IsInsideScrollableChild(src, sv, e.Delta))
            return;

        double stepPx = Math.Max(46.0, SystemParameters.WheelScrollLines * 22.0);
        double deltaPx = -(e.Delta / 120.0) * stepPx;
        state.AddDelta(deltaPx);
        e.Handled = true;
    }

    private static bool IsInsideScrollableChild(DependencyObject src, ScrollViewer owner, int wheelDelta)
    {
        DependencyObject? cur = src;
        while (cur != null && !ReferenceEquals(cur, owner))
        {
            if (cur is ScrollViewer child && !ReferenceEquals(child, owner) && child.ScrollableHeight > 0.5)
            {
                if ((wheelDelta > 0 && child.VerticalOffset > 0.5) ||
                    (wheelDelta < 0 && child.VerticalOffset < child.ScrollableHeight - 0.5))
                {
                    return true;
                }
            }
            cur = VisualTreeHelper.GetParent(cur) ?? LogicalTreeHelper.GetParent(cur);
        }
        return false;
    }

    private static void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (sender is ScrollViewer sv && sv.GetValue(StateProperty) is ScrollInertiaState state)
        {
            state.SyncIfExternalScroll(sv.VerticalOffset);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ScrollViewer sv && sv.GetValue(StateProperty) is ScrollInertiaState state)
        {
            state.Detach();
        }
    }

    private sealed class ScrollInertiaState
    {
        private readonly ScrollViewer _sv;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double _currentOffset;
        private double _targetOffset;
        private double _lastFrameSec;
        private bool _attached;
        private bool _applyingInternalScroll;

        public ScrollInertiaState(ScrollViewer sv)
        {
            _sv = sv;
            _currentOffset = sv.VerticalOffset;
            _targetOffset = _currentOffset;
        }

        public void AddDelta(double deltaPx)
        {
            if (!_attached)
            {
                _currentOffset = _sv.VerticalOffset;
                _targetOffset = _currentOffset;
            }
            _targetOffset = Math.Clamp(_targetOffset + deltaPx, 0.0, _sv.ScrollableHeight);
            EnsureAttached();
        }

        public void SyncIfExternalScroll(double actualOffset)
        {
            if (_applyingInternalScroll) return;
            _currentOffset = actualOffset;
            _targetOffset = actualOffset;
            Detach();
        }

        private void EnsureAttached()
        {
            if (_attached) return;
            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
            _attached = true;
        }

        public void Detach()
        {
            if (!_attached) return;
            CompositionTarget.Rendering -= OnRendering;
            _attached = false;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameSec;
            _lastFrameSec = now;
            if (dt <= 0) return;

            double max = _sv.ScrollableHeight;
            _targetOffset = Math.Clamp(_targetOffset, 0.0, max);

            double speed = GetDampingSpeed(_sv);
            double next = StepExponentialInertia(_currentOffset, _targetOffset, dt, speed);

            _applyingInternalScroll = true;
            try
            {
                _currentOffset = next;
                _sv.ScrollToVerticalOffset(next);
            }
            finally
            {
                _applyingInternalScroll = false;
            }

            if (Math.Abs(_targetOffset - _currentOffset) <= 0.15)
            {
                Detach();
            }
        }
    }
}
