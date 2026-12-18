using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Mascot.Physics;

public sealed class EyeGazePhysics
{
    public NaturalEyeMovementEngine Engine { get; } = new();

    public double LeftPupilOffsetX => Engine.LeftPupilOffsetX;
    public double LeftPupilOffsetY => Engine.LeftPupilOffsetY;
    public double RightPupilOffsetX => Engine.RightPupilOffsetX;
    public double RightPupilOffsetY => Engine.RightPupilOffsetY;
    public double SecondsSinceCursorMoved => Engine.SecondsSinceCursorMoved;
    public double CursorProximity => Engine.CursorProximity;

    public static (double MaxRadiusX, double MaxRadiusY) ComputeAllowedTravel(
        double eyeWidth,
        double eyeHeight,
        double irisSizeRatio)
        => NaturalEyeMovementEngine.ComputeAllowedTravel(eyeWidth, eyeHeight, irisSizeRatio, 1.0);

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
        double normalizedMag = Math.Tanh(dist / (220.0 / sens));
        return ClampToEllipse((dx / dist) * maxX * normalizedMag, (dy / dist) * maxY * normalizedMag, maxX, maxY);
    }

    public static (double X, double Y) ClampToEllipse(double x, double y, double maxX, double maxY)
        => NaturalEyeMovementEngine.ClampToEllipse(x, y, maxX, maxY);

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
        var eye = new EyePreset
        {
            EyeWidth = eyeWidth,
            EyeHeight = eyeHeight,
            IrisSizeRatio = irisSizeRatio,
            CursorTrackingEnabled = cursorTrackingEnabled,
            CursorSensitivity = sensitivity,
            IdleGazeEnabled = idleGazeEnabled,
            AnimationSpeed = animationSpeed
        };
        var opts = new NaturalGazeOptions(
            cursorTrackingEnabled, sensitivity, 1.0, 0.72, 0.85, 0.25, 0.35, 1.0, 0.78, 1.0, 0.85,
            idleGazeEnabled, animationSpeed);
        Engine.Update(dtSeconds, leftEyeCenterX, leftEyeCenterY, rightEyeCenterX, rightEyeCenterY, cursorX, cursorY, eye, opts, MascotExpression.Neutral);
    }

    public void UpdateNatural(
        double dtSeconds,
        EyePreset eyePreset,
        CustomizationProfile? profile,
        double leftEyeCenterX,
        double leftEyeCenterY,
        double rightEyeCenterX,
        double rightEyeCenterY,
        double cursorX,
        double cursorY,
        MascotExpression activeExpression)
    {
        var opts = NaturalGazeOptions.FromPresetAndProfile(eyePreset, profile);
        Engine.Update(dtSeconds, leftEyeCenterX, leftEyeCenterY, rightEyeCenterX, rightEyeCenterY, cursorX, cursorY, eyePreset, opts, activeExpression);
    }

    public void LookDirection(MascotExpression directionHint, double eyeWidth, double eyeHeight, double irisRatio)
        => Engine.LookDirection(directionHint, eyeWidth, eyeHeight, irisRatio);
}
