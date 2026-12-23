using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Mascot.Engine;

namespace GogoGaga.Modules.Services;

public sealed class MascotReactionService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;
    private readonly MascotEngineController _controller;
    private DateTime _lastApproachTriggerUtc = DateTime.MinValue;
    private bool _wasNearCursor;

    public MascotReactionService(
        ISettingsService settings,
        IActivityBus activityBus,
        MascotEngineController controller)
    {
        _settings = settings;
        _activityBus = activityBus;
        _controller = controller;
        _controller.EventFilter = IsReactionAllowed;
        _activityBus.ActivityPublished += OnActivityPublished;
        ApplyPersonality();
    }

    private bool IsReactionAllowed(AppActivityEvent e)
    {
        var p = _settings.Current;
        return e.Source switch
        {
            "Music" => p.ReactOnMusic,
            "GogoGaga Drop" => p.ReactOnFileTransfer,
            "Search" or "CommandPalette" or "Command Palette" => p.ReactOnSearch,
            "SystemWarning" => p.ReactOnSystemWarning,
            "Timer" or "Reminder" or "System" => p.ReactOnNotifications,
            _ => true
        };
    }

    public void ApplyPersonality()
    {
        var p = _settings.Current;
        var baseExpr = p.MascotPersonality switch
        {
            MascotPersonality.Playful => MascotExpression.Playful,
            MascotPersonality.Curious => MascotExpression.Curious,
            MascotPersonality.Professional => MascotExpression.Focused,
            MascotPersonality.Energetic => MascotExpression.Excited,
            MascotPersonality.Sleepy => MascotExpression.Sleepy,
            _ => MascotExpression.Relaxed
        };
        _controller.SetBaseExpression(baseExpr);
    }

    public void EvaluateCursorApproach(double proximity)
    {
        var p = _settings.Current;
        if (!p.ReactOnCursorApproach) return;

        bool isNear = proximity > 0.78;
        if (isNear && !_wasNearCursor && (DateTime.UtcNow - _lastApproachTriggerUtc) > TimeSpan.FromSeconds(8))
        {
            _lastApproachTriggerUtc = DateTime.UtcNow;
            _controller.TriggerReaction(MascotExpression.Curious, 1.8);
        }
        _wasNearCursor = isNear;
    }

    private void OnActivityPublished(object? sender, AppActivityEvent e)
    {
        var p = _settings.Current;
        if (!IsReactionAllowed(e)) return;

        if (e.SuggestedExpression.HasValue)
        {
            int scaledMs = (int)Math.Clamp(e.ReactionDurationMs * p.MascotReactionFrequency, 600, 5000);
            if (!e.IsPersistentState)
                _controller.TriggerReaction(e.SuggestedExpression.Value, scaledMs / 1000.0);
        }

        if (p.MascotReactionSoundEnabled && p.NotificationSoundEnabled && e.SuggestedExpression is MascotExpression.Excited or MascotExpression.Happy)
        {
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }
    }

    public void Dispose()
    {
        _activityBus.ActivityPublished -= OnActivityPublished;
    }
}
