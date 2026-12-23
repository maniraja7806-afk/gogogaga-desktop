using GogoGaga.Domain.Enums;

namespace GogoGaga.Modules.Services;

public enum ShellMoveOutcome
{
    None = 0,
    StartDrag = 1,
    ContinueDrag = 2,
    LockedWarning = 3
}

public enum ShellReleaseOutcome
{
    None = 0,
    ToggleExpand = 1,
    CommitDrag = 2
}

public sealed class FloatingIslandInteractionController
{
    private const long ToggleDeduplicationWindowMs = 260;
    private const long ExplicitCollapseSuppressMs = 650;

    private bool _isPressed;
    private bool _isDragging;
    private bool _pressedOnInteractiveControl;
    private bool _pressedOnExpandedMascot;
    private bool _explicitCollapseSuppressHover;
    private long _lastExplicitCollapseMs = -10000;
    private double _pressStartScreenX;
    private double _pressStartScreenY;
    private long _lastToggleTimestampMs = -10000;

    public bool IsPressed => _isPressed;
    public bool IsDragging => _isDragging;
    public bool IsHoverExpandSuppressed => _explicitCollapseSuppressHover;

    public void BeginPress(
        double cursorScreenX,
        double cursorScreenY,
        bool hitInteractiveControl,
        bool hitExpandedMascot)
    {
        if (hitInteractiveControl)
        {
            CancelPress();
            return;
        }

        _isPressed = true;
        _isDragging = false;
        _pressedOnInteractiveControl = false;
        _pressedOnExpandedMascot = hitExpandedMascot;
        _pressStartScreenX = cursorScreenX;
        _pressStartScreenY = cursorScreenY;
    }

    public ShellMoveOutcome HandleMove(
        double cursorScreenX,
        double cursorScreenY,
        double dpiScale,
        double minHorizDragDip,
        double minVertDragDip,
        bool dragEnabled,
        bool isPositionLocked)
    {
        if (!_isPressed) return ShellMoveOutcome.None;

        if (_isDragging)
            return ShellMoveOutcome.ContinueDrag;

        double safeDpi = dpiScale > 0 ? dpiScale : 1.0;
        double dxDip = Math.Abs(cursorScreenX - _pressStartScreenX) / safeDpi;
        double dyDip = Math.Abs(cursorScreenY - _pressStartScreenY) / safeDpi;

        double horizThresh = Math.Max(4.0, minHorizDragDip);
        double vertThresh = Math.Max(4.0, minVertDragDip);

        if (dxDip < horizThresh && dyDip < vertThresh)
            return ShellMoveOutcome.None;

        if (!dragEnabled || isPositionLocked)
        {
            return isPositionLocked ? ShellMoveOutcome.LockedWarning : ShellMoveOutcome.None;
        }

        _isDragging = true;
        return ShellMoveOutcome.StartDrag;
    }

    public ShellReleaseOutcome EndPress(
        int clickCount,
        bool requiresDoubleClick,
        bool holdActionTriggered,
        bool hitInteractiveControl,
        bool hitExpandedMascot,
        long nowMs)
    {
        bool wasPressed = _isPressed;
        bool wasDragging = _isDragging;
        bool wasExpandedMascot = _pressedOnExpandedMascot;
        CancelPress();

        if (wasDragging)
            return ShellReleaseOutcome.CommitDrag;

        if (!wasPressed || holdActionTriggered || hitInteractiveControl || _pressedOnInteractiveControl)
            return ShellReleaseOutcome.None;

        if (hitExpandedMascot || wasExpandedMascot)
            return ShellReleaseOutcome.None;

        bool clickMatches = requiresDoubleClick
            ? clickCount >= 2
            : clickCount == 1;

        if (!clickMatches)
            return ShellReleaseOutcome.None;

        if (nowMs - _lastToggleTimestampMs < ToggleDeduplicationWindowMs)
            return ShellReleaseOutcome.None;

        _lastToggleTimestampMs = nowMs;
        return ShellReleaseOutcome.ToggleExpand;
    }

    public void CancelPress()
    {
        _isPressed = false;
        _isDragging = false;
        _pressedOnInteractiveControl = false;
        _pressedOnExpandedMascot = false;
    }

    public void MarkExplicitCollapse(long nowMs)
    {
        _explicitCollapseSuppressHover = true;
        _lastExplicitCollapseMs = nowMs;
    }

    public void NotifyPointerExitedShell()
    {
        _explicitCollapseSuppressHover = false;
    }

    public bool CanExpandOnHover(
        bool isExpanded,
        bool isTransitioning,
        bool expandOnHover,
        NotchOpenTrigger openTrigger,
        long nowMs)
    {
        if (!ShouldExpandOnHover(isExpanded, expandOnHover, openTrigger, _isDragging))
            return false;

        if (isTransitioning)
            return false;

        if (_explicitCollapseSuppressHover && (nowMs - _lastExplicitCollapseMs) < ExplicitCollapseSuppressMs)
            return false;

        return !_explicitCollapseSuppressHover;
    }

    public static bool ShouldExpandOnHover(
        bool isExpanded,
        bool expandOnHover,
        NotchOpenTrigger openTrigger,
        bool isDragging)
        => !isExpanded && expandOnHover && openTrigger == NotchOpenTrigger.Hover && !isDragging;

    public static bool ShouldCollapseOnPointerExit(
        bool isExpanded,
        bool isPinned,
        bool autoCollapse,
        bool moveAwayCollapseEnabled,
        bool isQuickNoteFocused,
        bool isDragging,
        bool isContextMenuOpen)
        => isExpanded
           && !isPinned
           && autoCollapse
           && moveAwayCollapseEnabled
           && !isQuickNoteFocused
           && !isDragging
           && !isContextMenuOpen;
}
