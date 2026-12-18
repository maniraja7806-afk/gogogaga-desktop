using GogoGaga.Domain.Enums;

namespace GogoGaga.Mascot.Physics;

public sealed class EyeGazePhysics
{
    private double _leftX;
    private double _leftY;
    private double _rightX;
    private double _rightY;

    private double _idleTargetX;
    private double _idleTargetY;
    private double _idleTimerSeconds;
    private double _nextIdleChangeSeconds = 2.5;
    private double _sinceCursorMovedSeconds;
    private double _lastCursorX = double.NaN;
    private double _lastCursorY = double.NaN;
    private readonly Random _rng = new();

    public double LeftPupilOffsetX => _leftX;
    public double LeftPupilOffsetY => _leftY;
    public double RightPupilOffsetX => _rightX;
    public double RightPupilOffsetY => _rightY;
    public double SecondsSinceCursorMoved => _sinceCursorMovedSeconds;
    public double CursorProximity { get; private set; } // 0 = far, 1 = close to eyes

    public static (double MaxRadiusX, double MaxRadiusY) ComputeAllowedTravel(
        double eyeWidth,
        double eyeHeight,
        double irisSizeRatio)
    {
        double minDim = Math.Min(eyeWidth, eyeHeight);
        double irisRadius = (minDim * Math.Clamp(irisSizeRatio, 0.2, 0.92)) * 0.5;
        double rx = Math.Max(1.0, eyeWidth * 0.5 - irisRadius - 1.5);
        double ry = Math.Max(1.0, eyeHeight * 0.5 - irisRadius - 1.5);
        return (rx, ry);
    }

    public static (double OffsetX, double OffsetY) ComputeConstrainedTarget(
        double eyeCenterScreenX,
        double eyeCenterScreenY,
        double cursorScreenX,
        double cursorScreenY,
        double eyeWidth,
        double eyeHeight,
        double irisSizeRatio,
        double sensitivity)
    {
        var (maxX, maxY) = ComputeAllowedTravel(eyeWidth, eyeHeight, irisSizeRatio);

        double dx = cursorScreenX - eyeCenterScreenX;
        double dy = cursorScreenY - eyeCenterScreenY;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001) return (0, 0);

        double sens = Math.Clamp(sensitivity, 0.1, 3.0);
        // Smooth distance curve: responsive near the mascot, saturating smoothly across screen
        double normalizedMag = Math.Tanh(dist / (220.0 / sens));

        double ux = dx / dist;
        double uy = dy / dist;

        double targetX = ux * maxX * normalizedMag;
        double targetY = uy * maxY * normalizedMag;

        return ClampToEllipse(targetX, targetY, maxX, maxY);
    }

    public static (double X, double Y) ClampToEllipse(double x, double y, double maxX, double maxY)
    {
        if (maxX <= 0 || maxY <= 0) return (0, 0);
        double norm = (x * x) / (maxX * maxX) + (y * y) / (maxY * maxY);
        if (norm <= 1.0) return (x, y);
        double scale = 1.0 / Math.Sqrt(norm);
        return (x * scale, y * scale);
    }

    public void Update(
        double dtSeconds,
        double leftEyeCenterX,
        double leftEyeCenterY,
        double rightEyeCenterX,
        double rightEyeCenterY,
        double cursorX,
        double cursorY,
        double eyeWidth,
        double eyeHeight,
        double irisSizeRatio,
        bool cursorTrackingEnabled,
        double sensitivity,
        bool idleGazeEnabled,
        double animationSpeed)
    {
        dtSeconds = Math.Clamp(dtSeconds, 0.001, 0.1);
        var (maxX, maxY) = ComputeAllowedTravel(eyeWidth, eyeHeight, irisSizeRatio);

        bool cursorMoved = double.IsNaN(_lastCursorX) ||
                           Math.Abs(cursorX - _lastCursorX) > 2.5 ||
                           Math.Abs(cursorY - _lastCursorY) > 2.5;

        if (cursorMoved)
        {
            _lastCursorX = cursorX;
            _lastCursorY = cursorY;
            _sinceCursorMovedSeconds = 0;
        }
        else
        {
            _sinceCursorMovedSeconds += dtSeconds;
        }

        double targetLX = 0, targetLY = 0, targetRX = 0, targetRY = 0;

        if (cursorTrackingEnabled && (!idleGazeEnabled || _sinceCursorMovedSeconds < 4.5))
        {
            (targetLX, targetLY) = ComputeConstrainedTarget(
                leftEyeCenterX, leftEyeCenterY, cursorX, cursorY,
                eyeWidth, eyeHeight, irisSizeRatio, sensitivity);

            (targetRX, targetRY) = ComputeConstrainedTarget(
                rightEyeCenterX, rightEyeCenterY, cursorX, cursorY,
                eyeWidth, eyeHeight, irisSizeRatio, sensitivity);
        }
        else if (idleGazeEnabled)
        {
            _idleTimerSeconds += dtSeconds * Math.Clamp(animationSpeed, 0.3, 2.5);
            if (_idleTimerSeconds >= _nextIdleChangeSeconds)
            {
                _idleTimerSeconds = 0;
                _nextIdleChangeSeconds = 1.6 + _rng.NextDouble() * 2.4;
                if (_rng.NextDouble() < 0.35)
                {
                    // Return to neutral
                    _idleTargetX = 0;
                    _idleTargetY = 0;
                }
                else
                {
                    double angle = _rng.NextDouble() * Math.PI * 2;
                    double mag = 0.35 + _rng.NextDouble() * 0.45;
                    (_idleTargetX, _idleTargetY) = ClampToEllipse(
                        Math.Cos(angle) * maxX * mag,
                        Math.Sin(angle) * maxY * mag,
                        maxX, maxY);
                }
            }
            targetLX = targetRX = _idleTargetX;
            targetLY = targetRY = _idleTargetY;
        }

        double midX = (leftEyeCenterX + rightEyeCenterX) * 0.5;
        double midY = (leftEyeCenterY + rightEyeCenterY) * 0.5;
        double midDist = Math.Sqrt(Math.Pow(cursorX - midX, 2) + Math.Pow(cursorY - midY, 2));
        double targetProximity = cursorTrackingEnabled
            ? Math.Clamp(1.0 - (midDist - 24.0) / 220.0, 0.0, 1.0)
            : 0.0;

        double smooth = 1.0 - Math.Exp(-14.0 * Math.Clamp(animationSpeed, 0.4, 2.5) * dtSeconds);
        CursorProximity += (targetProximity - CursorProximity) * smooth;
        _leftX += (targetLX - _leftX) * smooth;
        _leftY += (targetLY - _leftY) * smooth;
        _rightX += (targetRX - _rightX) * smooth;
        _rightY += (targetRY - _rightY) * smooth;

        (_leftX, _leftY) = ClampToEllipse(_leftX, _leftY, maxX, maxY);
        (_rightX, _rightY) = ClampToEllipse(_rightX, _rightY, maxX, maxY);
    }

    public void LookDirection(MascotExpression directionHint, double eyeWidth, double eyeHeight, double irisRatio)
    {
        var (maxX, maxY) = ComputeAllowedTravel(eyeWidth, eyeHeight, irisRatio);
        _idleTargetX = directionHint == MascotExpression.Thinking ? maxX * 0.55 : 0;
        _idleTargetY = directionHint == MascotExpression.Thinking ? -maxY * 0.45 : 0;
    }
}
