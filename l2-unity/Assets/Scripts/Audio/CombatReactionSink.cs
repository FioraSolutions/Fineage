/// <summary>Visual side of a hit: the target's reaction animation. Sound is the cue sink's business.</summary>
public sealed class CombatReactionSink : ICombatReactionSink
{
    public void ShowHitReaction(object target, int targetId, bool crit, bool shielded)
    {
        if (target is Entity entity)
            entity.PlayHitReaction(crit, shielded);
    }
}
