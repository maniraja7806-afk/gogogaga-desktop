using GogoGaga.Core.Events;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Physics;

namespace GogoGaga.Mascot.Engine;

public sealed class MascotAnimationState
{
    public double BlinkOpenness { get; set; } = 1.0; // 1 = open, 0 = closed
    public double PupilScale { get; set; } = 1.0;
    public double CursorProximity { get; set; } // 0 = far, 1 = close
    public double BobOffsetY { get; set; }
    public double PulsePhase { get; set; }
    public MascotExpression ActiveExpression { get; set; } = MascotExpression.Neutral;
    public double ExpressionBlend { get; set; } = 1.0;
}

public sealed class MascotEngineController : IDisposable
{
    private readonly IActivityBus _activityBus;
    private readonly Random _rng = new();

    private double _blinkCountdown = 3.5;
    private bool _isBlinking;
    private double _blinkProgress;
    private bool _doubleBlinkPending;
    private double _doubleBlinkDelay;

    private MascotExpression _baseExpression = MascotExpression.Neutral;
    private MascotExpression? _transientExpression;
    private double _transientRemainingSeconds;
    private MascotExpression? _persistentActivityExpression;
    private double _elapsedSeconds;

    public EyeGazePhysics GazePhysics { get; } = new();
    public MascotAnimationState State { get; } = new();
    public Func<AppActivityEvent, bool>? EventFilter { get; set; }

    public MascotEngineController(IActivityBus activityBus)
    {
        _activityBus = activityBus;
        _activityBus.ActivityPublished += OnActivityPublished;
    }

    public void SetBaseExpression(MascotExpression expression)
    {
        _baseExpression = expression;
    }

    public void TriggerReaction(MascotExpression expression, double durationSeconds = 2.5)
    {
        _transientExpression = expression;
        _transientRemainingSeconds = Math.Max(0.4, durationSeconds);
    }

    public void SetPersistentStateExpression(MascotExpression? expression)
    {
        _persistentActivityExpression = expression;
    }

    private void OnActivityPublished(object? sender, AppActivityEvent e)
    {
        if (EventFilter != null && !EventFilter(e)) return;
        if (e.SuggestedExpression == null) return;
        if (e.IsPersistentState)
        {
            _persistentActivityExpression = e.SuggestedExpression == MascotExpression.Neutral
                ? null
                : e.SuggestedExpression;
        }
        else
        {
            TriggerReaction(e.SuggestedExpression.Value, e.ReactionDurationMs / 1000.0);
        }
    }

    public void Step(
        double dtSeconds,
        EyePreset eyePreset,
        double leftEyeCenterX,
        double leftEyeCenterY,
        double rightEyeCenterX,
        double rightEyeCenterY,
        double cursorX,
        double cursorY)
    {
        dtSeconds = Math.Clamp(dtSeconds, 0.001, 0.1);
        _elapsedSeconds += dtSeconds;

        double animSpeed = Math.Clamp(eyePreset.AnimationSpeed, 0.3, 2.5);
        State.PulsePhase = _elapsedSeconds * 2.2 * animSpeed;
        State.BobOffsetY = Math.Sin(_elapsedSeconds * 2.0 * animSpeed) * 1.6;

        // Transient reaction countdown
        if (_transientExpression.HasValue)
        {
            _transientRemainingSeconds -= dtSeconds;
            if (_transientRemainingSeconds <= 0)
                _transientExpression = null;
        }

        // Determine active expression
        var targetExpr = _transientExpression
            ?? _persistentActivityExpression
            ?? (GazePhysics.SecondsSinceCursorMoved > 45.0 && eyePreset.IdleGazeEnabled && _baseExpression == MascotExpression.Neutral
                ? MascotExpression.Sleepy
                : _baseExpression);

        if (State.ActiveExpression != targetExpr)
        {
            State.ActiveExpression = targetExpr;
            State.ExpressionBlend = 0.25;
        }
        else
        {
            State.ExpressionBlend = Math.Min(1.0, State.ExpressionBlend + dtSeconds * 6.0);
        }

        // Blinking state machine
        UpdateBlinking(dtSeconds, eyePreset, animSpeed);

        // Pupil dilation per expression
        double desiredPupilScale = State.ActiveExpression switch
        {
            MascotExpression.Surprised or MascotExpression.Excited => 1.28,
            MascotExpression.Curious or MascotExpression.NotificationReaction => 1.15,
            MascotExpression.Focused or MascotExpression.Angry => 0.78,
            MascotExpression.Sleepy or MascotExpression.Relaxed => 0.88,
            _ => 1.0
        };
        State.PupilScale += (desiredPupilScale - State.PupilScale) * Math.Min(1.0, dtSeconds * 10.0);

        // Cursor-following gaze physics
        GazePhysics.Update(
            dtSeconds,
            leftEyeCenterX, leftEyeCenterY,
            rightEyeCenterX, rightEyeCenterY,
            cursorX, cursorY,
            eyePreset.EyeWidth, eyePreset.EyeHeight, eyePreset.IrisSizeRatio,
            eyePreset.CursorTrackingEnabled, eyePreset.CursorSensitivity,
            eyePreset.IdleGazeEnabled, animSpeed);

        State.CursorProximity = GazePhysics.CursorProximity;
    }

    private void UpdateBlinking(double dtSeconds, EyePreset eyePreset, double animSpeed)
    {
        if (State.ActiveExpression == MascotExpression.Happy || State.ActiveExpression == MascotExpression.Playful)
        {
            State.BlinkOpenness = 0.88;
            return;
        }

        double baseOpenness = State.ActiveExpression == MascotExpression.Sleepy ? 0.38 : 1.0;

        if (_doubleBlinkPending && !_isBlinking)
        {
            _doubleBlinkDelay -= dtSeconds;
            if (_doubleBlinkDelay <= 0)
            {
                _doubleBlinkPending = false;
                _isBlinking = true;
                _blinkProgress = 0;
            }
        }

        if (_isBlinking)
        {
            double blinkSpeed = State.ActiveExpression == MascotExpression.Sleepy ? 3.2 : 6.2 * animSpeed;
            _blinkProgress += dtSeconds * blinkSpeed;
            if (_blinkProgress >= 1.0)
            {
                _isBlinking = false;
                _blinkProgress = 0;
                State.BlinkOpenness = baseOpenness;
            }
            else
            {
                // Smooth close-open curve
                double closeAmount = Math.Sin(_blinkProgress * Math.PI);
                State.BlinkOpenness = baseOpenness * (1.0 - closeAmount);
            }
        }
        else
        {
            _blinkCountdown -= dtSeconds;
            if (_blinkCountdown <= 0)
            {
                _isBlinking = true;
                _blinkProgress = 0;
                double freq = Math.Clamp(eyePreset.BlinkFrequencySeconds, 1.2, 12.0);
                _blinkCountdown = freq * (0.65 + _rng.NextDouble() * 0.7);
                if (_rng.NextDouble() < 0.18)
                {
                    _doubleBlinkPending = true;
                    _doubleBlinkDelay = 0.18;
                }
            }
            else
            {
                State.BlinkOpenness += (baseOpenness - State.BlinkOpenness) * Math.Min(1.0, dtSeconds * 8.0);
            }
        }
    }

    public void Dispose()
    {
        _activityBus.ActivityPublished -= OnActivityPublished;
    }
}
