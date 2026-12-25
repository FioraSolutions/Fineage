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

    /// <summary>
    /// The run outlived its plan (#2226 5b S4, run watchdog): the server's whole cast (MagicSkillUse.CastTime = Mobius
    /// skillTime, Creature.java:1809-1815) and the plan's phase walls are both over on the animation clock and no phase
    /// finish came. Only the track is released (<see cref="TrackOwnerRegistry.Expire"/>); the cast lease stays the server's.
    /// </summary>
    Expired = 4,

    /// <summary>
    /// Locomotion took the body while the run was still playing (#2809): the chain stops so a later phase
    /// (e.g. CastEnd) cannot start mid-run; projectile delivery may continue via <see cref="SkillCastSession.Preempt"/>.
    /// </summary>
    Moved = 5,
}
