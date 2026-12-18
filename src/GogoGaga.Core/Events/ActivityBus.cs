using GogoGaga.Domain.Enums;

namespace GogoGaga.Core.Events;

public sealed record AppActivityEvent(
    string Source,
    string Summary,
    MascotExpression? SuggestedExpression = null,
    int ReactionDurationMs = 2600,
    bool IsPersistentState = false);

public interface IActivityBus
{
    event EventHandler<AppActivityEvent>? ActivityPublished;
    void Publish(AppActivityEvent activity);
}

public sealed class ActivityBus : IActivityBus
{
    public event EventHandler<AppActivityEvent>? ActivityPublished;

    public void Publish(AppActivityEvent activity)
    {
        ActivityPublished?.Invoke(this, activity);
    }
}
