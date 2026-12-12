using UnityEngine;

/// <summary>
/// The one formula of the SpAtk playback speed from the server's cast time (skill-flow step 4b, #2167).
/// Before this class the same arithmetic lived in <c>PlayerStateSpAtk.OnStateEnter</c> (the speed the animator really
/// plays) and in <c>PlayerStateSpAtk.TryEstimateWallDuration</c> (the wall time the skill FX follow), so the two could
/// drift apart. Both now call these functions.
/// <para>
/// Input is only the server's MagicSkillUse hit time in ms — Mobius skillTime, already scaled by cast/atk speed and
/// clamped (Creature.java:1809-1832, sent at :1943); the client never re-derives that scale.
/// </para>
/// </summary>
public static class SpAtkSpeedMath
{
    /// <summary>Network/animator compensation taken off the server cast time (the single source).</summary>
    public const float HitTimeCompensationSeconds = 0.08f;

    /// <summary>Shortest hit time a SpAtk clip is fitted to (the single source).</summary>
    public const float MinServerHitSeconds = 0.1f;

    /// <summary>Normalized clip time at which the SpAtk state hands over to idle (the single source).</summary>
    public const float SwitchToIdleNormalizedTime = 0.95f;

    /// <summary>Server cast seconds minus the compensation, never below <see cref="MinServerHitSeconds"/>.</summary>
    public static float HitSeconds(int serverCastMs)
    {
        return Mathf.Max(MinServerHitSeconds, (serverCastMs / 1000f) - HitTimeCompensationSeconds);
    }

    /// <summary>
    /// Self-buff gesture (SpAtk06): the whole clip (to SwitchToIdle) ends with the server cast. One Try, so the
    /// speed cannot be computed without the precondition: false = the cast is too short to fit a gesture
    /// (below <see cref="MinServerHitSeconds"/> after compensation) or the clip has no length; nothing is clamped.
    /// </summary>
    public static bool TryGesture(int serverCastMs, float clipLength, out float gestureSeconds, out float linearSpeed)
    {
        gestureSeconds = (serverCastMs / 1000f) - HitTimeCompensationSeconds;
        linearSpeed = 0f;
        if (gestureSeconds < MinServerHitSeconds || !(clipLength > 0f))
            return false;

        linearSpeed = (SwitchToIdleNormalizedTime * clipLength) / gestureSeconds;
        return true;
    }

    /// <summary>One linear speed for the whole clip: the hit window centre lands on the compensated server hit time.</summary>
    public static float HitWindowSpeed(float hitWindowCenterInClip, int serverCastMs)
    {
        return hitWindowCenterInClip / HitSeconds(serverCastMs);
    }

    /// <summary>
    /// Wall time until SwitchToIdle at <paramref name="linearSpeed"/>. A speed or clip length that is not a positive
    /// number is a data error, reported by the caller — never floored to a fake value.
    /// </summary>
    public static bool TryWallSeconds(float clipLength, float linearSpeed, out float wallSeconds)
    {
        wallSeconds = 0f;
        if (!(clipLength > 0f) || !(linearSpeed > 0f) || float.IsInfinity(linearSpeed))
            return false;

        wallSeconds = (SwitchToIdleNormalizedTime * clipLength) / linearSpeed;
        return true;
    }
}
