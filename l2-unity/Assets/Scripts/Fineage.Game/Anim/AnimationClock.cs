using UnityEngine;

/// <summary>
/// THE clock of the animation track (#2226 5b S4): the phase awaits (cast playable wall time) and the run watchdog read
/// the same source, so a run deadline is measured exactly like the phases it bounds. Production is Unity game time
/// (<see cref="UnityAnimationClock"/>); a deterministic implementation can be handed to <c>AnimationManager</c>.
/// </summary>
public interface IAnimationClock
{
    /// <summary>Seconds on this clock now.</summary>
    float Now { get; }
}

/// <summary>Unity game time (<c>Time.time</c>): the clock the cast playable has always measured phase walls on.</summary>
public sealed class UnityAnimationClock : IAnimationClock
{
    public static readonly UnityAnimationClock Instance = new UnityAnimationClock();

    UnityAnimationClock()
    {
    }

    public float Now => Time.time;
}
