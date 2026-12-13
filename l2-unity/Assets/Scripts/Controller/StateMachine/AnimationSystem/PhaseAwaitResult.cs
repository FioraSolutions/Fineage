/// <summary>
/// Why a phase await ended. A bare bool cannot tell "the cast was cancelled" from "a newer cast
/// took the track", and those two are different run outcomes (see
/// <see cref="SkillAnimationRunner"/>): a cancelled cast must not be reported as a supersede.
/// </summary>
public enum PhaseAwaitResult
{
    /// <summary>The clip / SMB phase finished: the chain advances.</summary>
    Completed = 0,

    /// <summary>A newer cast or attack on the same pawn took the track.</summary>
    Preempted = 1,

    /// <summary>The cast was cancelled for this pawn: stun, death, Escape, <c>MagicSkillCanceled</c>, despawn.</summary>
    Cancelled = 2,

    /// <summary>
    /// The pawn died (Die packet, Mobius Creature.doDie Creature.java:2451): the run ends as dead, not as an ordinary
    /// cancel, so its single final transition says why the chain stopped.
    /// </summary>
    Dead = 3,
}
