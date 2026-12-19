using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Mascot.Physics;

public sealed record NaturalGazeOptions(
    bool CursorTrackingEnabled = true,
    double Sensitivity = 1.0,
    double TrackingSpeed = 1.0,
    double Smoothness = 0.72,
    double SaccadeIntensity = 0.85,
    double AnticipationStrength = 0.25,
    double MicroMovementIntensity = 0.35,
    double IdleGazeFrequency = 1.0,
    double ConvergenceStrength = 0.78,
    double PupilMovementRange = 1.0,
    double NaturalMovementIntensity = 0.85,
    bool IdleGazeEnabled = true,
    double AnimationSpeed = 1.0)
{
    public static NaturalGazeOptions FromPresetAndProfile(EyePreset eye, CustomizationProfile? profile)
    {
        if (profile == null)
        {
            return new NaturalGazeOptions(
                eye.CursorTrackingEnabled,
                eye.CursorSensitivity,
                1.0, 0.72, 0.85, 0.25, 0.35, 1.0, 0.78, 1.0, 0.85,
                eye.IdleGazeEnabled,
                eye.AnimationSpeed);
        }

        return new NaturalGazeOptions(
            eye.CursorTrackingEnabled,
            eye.CursorSensitivity,
            profile.EyeTrackingSpeed,
            profile.EyeSmoothness,
            profile.SaccadeIntensity,
            profile.AnticipationStrength,
            profile.MicroMovementIntensity,
            profile.IdleGazeFrequency,
            profile.ConvergenceStrength,
            profile.PupilMovementRange,
            profile.NaturalMovementIntensity,
            eye.IdleGazeEnabled,
            eye.AnimationSpeed);
    }
}

public sealed class NaturalEyeMovementEngine
{
    private readonly Random _rng = new();

    private double _leftX;
    private double _leftY;
    private double _rightX;
    private double _rightY;

    private double _lastCursorX = double.NaN;
    private double _lastCursorY = double.NaN;
    private double _velX;
    private double _velY;

    private double _sinceCursorMovedSeconds;
    private double _idleTimerSeconds;
    private double _nextIdleChangeSeconds = 2.6;
    private double _idleTargetX;
    private double _idleTargetY;

    private double _microTimerSeconds;
    private double _microTargetX;
    private double _microTargetY;
    private double _thinkingCycleSeconds;

    public double LeftPupilOffsetX => _leftX;
    public double LeftPupilOffsetY => _leftY;
    public double RightPupilOffsetX => _rightX;
    public double RightPupilOffsetY => _rightY;

    public double TargetLeftX { get; private set; }
    public double TargetLeftY { get; private set; }
    public double TargetRightX { get; private set; }
    public double TargetRightY { get; private set; }

    public double GazeDirectionX { get; private set; }
    public double GazeDirectionY { get; private set; }

    public double AllowedRadiusX { get; private set; }
    public double AllowedRadiusY { get; private set; }

    public double CursorSpeedPxPerSec { get; private set; }
    public bool IsSaccading { get; private set; }
    public double ConvergenceAmount { get; private set; }
    public double CursorProximity { get; private set; }
    public double SecondsSinceCursorMoved => _sinceCursorMovedSeconds;

    public static CustomEyeShape ResolveEffectiveShape(EyeStyle style, CustomEyeShape customShape)
    {
        if (customShape != CustomEyeShape.Auto) return customShape;
        return style switch
        {
            EyeStyle.Vayli => CustomEyeShape.Pill,
            EyeStyle.Jade => CustomEyeShape.CatSlit,
            EyeStyle.Pixel => CustomEyeShape.RoundedRect,
            EyeStyle.Cyber or EyeStyle.Crystal => CustomEyeShape.Hexagon,
            EyeStyle.Neon => CustomEyeShape.RoundedRect,
            _ => CustomEyeShape.Oval
        };
    }

    public static (double MaxRadiusX, double MaxRadiusY) ComputeAllowedTravel(
        double eyeWidth,
        double eyeHeight,
        double irisSizeRatio,
        double pupilMovementRange = 1.0)
    {
        double minDim = Math.Min(eyeWidth, eyeHeight);
        double irisRadius = (minDim * Math.Clamp(irisSizeRatio, 0.2, 0.92)) * 0.5;
        double range = Math.Clamp(pupilMovementRange, 0.25, 1.25);
        double rx = Math.Max(1.0, (eyeWidth * 0.5 - irisRadius - 1.4) * range);
        double ry = Math.Max(1.0, (eyeHeight * 0.5 - irisRadius - 1.4) * range);
        return (rx, ry);
    }

    public static (double X, double Y) ClampToEyeShape(
        double x,
        double y,
        double maxX,
        double maxY,
        CustomEyeShape shape)
    {
        if (maxX <= 0 || maxY <= 0) return (0, 0);

        switch (shape)
        {
            case CustomEyeShape.RoundedRect:
            {
                // Superellipse (n = 4) matches rounded rectangle geometry cleanly
                double nx = Math.Abs(x) / maxX;
                double ny = Math.Abs(y) / maxY;
                double p4 = Math.Pow(nx, 4) + Math.Pow(ny, 4);
                if (p4 <= 1.0) return (x, y);
                double s = 1.0 / Math.Pow(p4, 0.25);
                return (x * s, y * s);
            }

            case CustomEyeShape.Hexagon:
            {
                // Hexagonal visor boundary envelope
                double nx = Math.Abs(x) / maxX;
                double ny = Math.Abs(y) / maxY;
                double edge1 = ny;
                double edge2 = nx + 0.48 * ny;
                double maxE = Math.Max(edge1, edge2);
                if (maxE <= 1.0) return (x, y);
                double s = 1.0 / maxE;
                return (x * s, y * s);
            }

            case CustomEyeShape.Almond:
            case CustomEyeShape.CatSlit:
            {
                // Tapered vertical allowance near corners for almond/cat-eye shapes
                double nx = Math.Clamp(x / maxX, -1.0, 1.0);
                double allowedY = maxY * Math.Pow(Math.Max(0.0, 1.0 - nx * nx), 0.72);
                double cx = Math.Clamp(x, -maxX, maxX);
                double cy = allowedY <= 0.2 ? 0 : Math.Clamp(y, -allowedY, allowedY);
                return (cx, cy);
            }

            case CustomEyeShape.Pill:
            {
                // Stadium / vertical pill shape
                if (maxY >= maxX)
                {
                    double straightHalf = maxY - maxX;
                    double cx = Math.Clamp(x, -maxX, maxX);
                    if (Math.Abs(y) <= straightHalf)
                        return (cx, y);
                    double capDy = y > 0 ? y - straightHalf : y + straightHalf;
                    double r2 = cx * cx + capDy * capDy;
                    if (r2 <= maxX * maxX) return (cx, y);
                    double s = maxX / Math.Sqrt(r2);
                    return (cx * s, (y > 0 ? straightHalf : -straightHalf) + capDy * s);
                }
                else
                {
                    return ClampToEllipse(x, y, maxX, maxY);
                }
            }

            default:
                return ClampToEllipse(x, y, maxX, maxY);
        }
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
        EyePreset eyePreset,
        NaturalGazeOptions options,
        MascotExpression activeExpression)
    {
        dtSeconds = Math.Clamp(dtSeconds, 0.001, 0.1);

        var shape = ResolveEffectiveShape(eyePreset.Style, eyePreset.CustomShape);
        var (maxX, maxY) = ComputeAllowedTravel(
            eyePreset.EyeWidth, eyePreset.EyeHeight, eyePreset.IrisSizeRatio, options.PupilMovementRange);
        AllowedRadiusX = maxX;
        AllowedRadiusY = maxY;

        // Track cursor velocity for anticipation & saccade detection
        bool initialized = !double.IsNaN(_lastCursorX);
        double rawDx = initialized ? cursorX - _lastCursorX : 0;
        double rawDy = initialized ? cursorY - _lastCursorY : 0;
        double rawDelta = Math.Sqrt(rawDx * rawDx + rawDy * rawDy);

        if (!initialized || rawDelta > 1.8)
        {
            if (initialized && dtSeconds > 0.0005)
            {
                double instVx = Math.Clamp(rawDx / dtSeconds, -3600, 3600);
                double instVy = Math.Clamp(rawDy / dtSeconds, -3600, 3600);
                _velX += (instVx - _velX) * Math.Min(1.0, dtSeconds * 16.0);
                _velY += (instVy - _velY) * Math.Min(1.0, dtSeconds * 16.0);
            }
            _lastCursorX = cursorX;
            _lastCursorY = cursorY;
            _sinceCursorMovedSeconds = 0;
        }
        else
        {
            _sinceCursorMovedSeconds += dtSeconds;
            double damp = Math.Exp(-14.0 * dtSeconds);
            _velX *= damp;
            _velY *= damp;
        }

        CursorSpeedPxPerSec = Math.Sqrt(_velX * _velX + _velY * _velY);

        // Controlled anticipation offset during fast cursor motion
        double naturalScale = Math.Clamp(options.NaturalMovementIntensity, 0.0, 1.5);
        double leadSec = Math.Clamp(options.AnticipationStrength, 0.0, 1.0) * 0.065 * naturalScale;
        double maxLeadPx = 110.0;
        double leadX = Math.Clamp(_velX * leadSec, -maxLeadPx, maxLeadPx);
        double leadY = Math.Clamp(_velY * leadSec, -maxLeadPx, maxLeadPx);
        double targetCursorX = cursorX + leadX;
        double targetCursorY = cursorY + leadY;

        double midX = (leftEyeCenterX + rightEyeCenterX) * 0.5;
        double midY = (leftEyeCenterY + rightEyeCenterY) * 0.5;
        double midDx = targetCursorX - midX;
        double midDy = targetCursorY - midY;
        double midDist = Math.Sqrt(midDx * midDx + midDy * midDy);

        GazeDirectionX = midDist > 0.001 ? midDx / midDist : 0;
        GazeDirectionY = midDist > 0.001 ? midDy / midDist : 0;

        CursorProximity = options.CursorTrackingEnabled
            ? Math.Clamp(1.0 - (midDist - 24.0) / 240.0, 0.0, 1.0)
            : 0.0;

        double sens = Math.Clamp(options.Sensitivity, 0.1, 3.0);
        double rawTgtLX = 0, rawTgtLY = 0, rawTgtRX = 0, rawTgtRY = 0;
        double idleThresholdSec = 4.2 / Math.Clamp(options.IdleGazeFrequency, 0.2, 2.5);

        if (activeExpression == MascotExpression.Thinking)
        {
            // Thinking glances slightly upward and pauses before blending back toward cursor
            _thinkingCycleSeconds += dtSeconds;
            double blendBack = Math.Clamp((_thinkingCycleSeconds - 1.2) / 1.5, 0.0, 1.0);
            var (lBaseX, lBaseY) = ComputeEyeTarget(leftEyeCenterX, leftEyeCenterY, targetCursorX, targetCursorY, maxX, maxY, sens, shape);
            var (rBaseX, rBaseY) = ComputeEyeTarget(rightEyeCenterX, rightEyeCenterY, targetCursorX, targetCursorY, maxX, maxY, sens, shape);
            double thinkX = maxX * 0.48;
            double thinkY = -maxY * 0.52;
            rawTgtLX = thinkX + (lBaseX - thinkX) * blendBack;
            rawTgtLY = thinkY + (lBaseY - thinkY) * blendBack;
            rawTgtRX = thinkX + (rBaseX - thinkX) * blendBack;
            rawTgtRY = thinkY + (rBaseY - thinkY) * blendBack;
        }
        else
        {
            _thinkingCycleSeconds = 0;
            if (options.CursorTrackingEnabled && (!options.IdleGazeEnabled || _sinceCursorMovedSeconds < idleThresholdSec))
            {
                // Independent per-eye vector calculation
                (rawTgtLX, rawTgtLY) = ComputeEyeTarget(leftEyeCenterX, leftEyeCenterY, targetCursorX, targetCursorY, maxX, maxY, sens, shape);
                (rawTgtRX, rawTgtRY) = ComputeEyeTarget(rightEyeCenterX, rightEyeCenterY, targetCursorX, targetCursorY, maxX, maxY, sens, shape);

                // Parallel vs near-field binocular convergence blending
                double convStrength = Math.Clamp(options.ConvergenceStrength, 0.0, 1.5) * naturalScale;
                double nearFactor = Math.Clamp(1.0 - (midDist - 20.0) / 360.0, 0.0, 1.0) * Math.Min(1.0, convStrength);
                ConvergenceAmount = nearFactor;

                var (parX, parY) = ComputeEyeTarget(midX, midY, targetCursorX, targetCursorY, maxX, maxY, sens, shape);
                rawTgtLX = parX + (rawTgtLX - parX) * nearFactor;
                rawTgtLY = parY + (rawTgtLY - parY) * nearFactor;
                rawTgtRX = parX + (rawTgtRX - parX) * nearFactor;
                rawTgtRY = parY + (rawTgtRY - parY) * nearFactor;

                // Prevent unnatural crossed-pupil inversion when cursor is directly between eye centres
                if (rawTgtLX < rawTgtRX - maxX * 0.85 && midDist > 20)
                {
                    double avgX = (rawTgtLX + rawTgtRX) * 0.5;
                    rawTgtLX = (rawTgtLX + avgX) * 0.5;
                    rawTgtRX = (rawTgtRX + avgX) * 0.5;
                }
            }
            else if (options.IdleGazeEnabled)
            {
                ConvergenceAmount = 0;
                UpdateIdleGazeTarget(dtSeconds, maxX, maxY, shape, options);
                rawTgtLX = rawTgtRX = _idleTargetX;
                rawTgtLY = rawTgtRY = _idleTargetY;
            }
        }

        // Subtle fixation micro-saccades (minimized in Focused expression and disabled when both tracking & idle gaze are off)
        double microFactor = activeExpression == MascotExpression.Focused ? 0.15 : 1.0;
        if ((options.CursorTrackingEnabled || options.IdleGazeEnabled) && CursorSpeedPxPerSec < 55.0 && naturalScale > 0.01 && options.MicroMovementIntensity > 0.01)
        {
            _microTimerSeconds += dtSeconds;
            if (_microTimerSeconds >= 0.42 + _rng.NextDouble() * 0.65)
            {
                _microTimerSeconds = 0;
                double amp = Math.Clamp(options.MicroMovementIntensity, 0.0, 1.0) * naturalScale * microFactor * 0.045;
                _microTargetX = (_rng.NextDouble() * 2 - 1) * maxX * amp;
                _microTargetY = (_rng.NextDouble() * 2 - 1) * maxY * amp;
            }
            rawTgtLX += _microTargetX;
            rawTgtLY += _microTargetY;
            rawTgtRX += _microTargetX;
            rawTgtRY += _microTargetY;
        }

        (TargetLeftX, TargetLeftY) = ClampToEyeShape(rawTgtLX, rawTgtLY, maxX, maxY, shape);
        (TargetRightX, TargetRightY) = ClampToEyeShape(rawTgtRX, rawTgtRY, maxX, maxY, shape);

        // Distinguish smooth pursuit vs controlled saccadic jump
        double errorL = Math.Sqrt(Math.Pow(TargetLeftX - _leftX, 2) + Math.Pow(TargetLeftY - _leftY, 2));
        double errorR = Math.Sqrt(Math.Pow(TargetRightX - _rightX, 2) + Math.Pow(TargetRightY - _rightY, 2));
        double maxErr = Math.Max(errorL, errorR);
        double saccadeTriggerDist = Math.Max(2.0, Math.Min(maxX, maxY) * 0.34);
        IsSaccading = (CursorSpeedPxPerSec > 620.0 || maxErr > saccadeTriggerDist) && options.SaccadeIntensity > 0.05;

        double baseSpeed = Math.Clamp(options.TrackingSpeed, 0.25, 2.5) * Math.Clamp(options.AnimationSpeed, 0.4, 2.2);
        double smoothness = Math.Clamp(options.Smoothness, 0.1, 1.0);
        double exprMult = activeExpression switch
        {
            MascotExpression.Sleepy => 0.48,
            MascotExpression.Focused => 1.22,
            MascotExpression.Surprised => 1.30,
            _ => 1.0
        };

        // Higher smoothness -> lower exponential alpha for velvet pursuit; saccade boosts responsiveness cleanly
        double pursuitRate = (20.0 - smoothness * 11.5) * baseSpeed * exprMult;
        double saccadeBoost = IsSaccading ? (1.0 + Math.Clamp(options.SaccadeIntensity, 0, 1.5) * 1.15) : 1.0;
        double alpha = 1.0 - Math.Exp(-pursuitRate * saccadeBoost * dtSeconds);

        _leftX += (TargetLeftX - _leftX) * alpha;
        _leftY += (TargetLeftY - _leftY) * alpha;
        _rightX += (TargetRightX - _rightX) * alpha;
        _rightY += (TargetRightY - _rightY) * alpha;

        (_leftX, _leftY) = ClampToEyeShape(_leftX, _leftY, maxX, maxY, shape);
        (_rightX, _rightY) = ClampToEyeShape(_rightX, _rightY, maxX, maxY, shape);
        (_leftX, _leftY) = ClampToEllipse(_leftX, _leftY, maxX, maxY);
        (_rightX, _rightY) = ClampToEllipse(_rightX, _rightY, maxX, maxY);
    }

    private void UpdateIdleGazeTarget(
        double dtSeconds,
        double maxX,
        double maxY,
        CustomEyeShape shape,
        NaturalGazeOptions options)
    {
        double freq = Math.Clamp(options.IdleGazeFrequency, 0.2, 2.5);
        _idleTimerSeconds += dtSeconds * Math.Clamp(options.AnimationSpeed, 0.3, 2.5) * freq;
        if (_idleTimerSeconds < _nextIdleChangeSeconds) return;

        _idleTimerSeconds = 0;
        _nextIdleChangeSeconds = (1.6 + _rng.NextDouble() * 2.4) / Math.Sqrt(freq);
        if (_rng.NextDouble() < 0.34)
        {
            _idleTargetX = 0;
            _idleTargetY = 0;
        }
        else
        {
            double angle = _rng.NextDouble() * Math.PI * 2;
            double mag = 0.32 + _rng.NextDouble() * 0.45;
            (_idleTargetX, _idleTargetY) = ClampToEyeShape(
                Math.Cos(angle) * maxX * mag,
                Math.Sin(angle) * maxY * mag,
                maxX, maxY, shape);
        }
    }

    private static (double X, double Y) ComputeEyeTarget(
        double eyeCenterX,
        double eyeCenterY,
        double cursorX,
        double cursorY,
        double maxX,
        double maxY,
        double sensitivity,
        CustomEyeShape shape)
    {
        double dx = cursorX - eyeCenterX;
        double dy = cursorY - eyeCenterY;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001) return (0, 0);

        double mag = Math.Tanh(dist / (220.0 / sensitivity));
        double ux = dx / dist;
        double uy = dy / dist;
        return ClampToEyeShape(ux * maxX * mag, uy * maxY * mag, maxX, maxY, shape);
    }

    public void LookDirection(MascotExpression directionHint, double eyeWidth, double eyeHeight, double irisRatio)
    {
        var (maxX, maxY) = ComputeAllowedTravel(eyeWidth, eyeHeight, irisRatio);
        _idleTargetX = directionHint == MascotExpression.Thinking ? maxX * 0.50 : 0;
        _idleTargetY = directionHint == MascotExpression.Thinking ? -maxY * 0.48 : 0;
    }
}
