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
    /// <summary>Server cast seconds minus the network/animator compensation, never below the minimum.</summary>
    public static float HitSeconds(int serverCastMs)
    {
        return Mathf.Max(
            PlayerStateSpAtk.MinServerHitSeconds,
            (serverCastMs / 1000f) - PlayerStateSpAtk.HitTimeCompensationSeconds);
    }

    /// <summary>
    /// Self-buff gesture (SpAtk06): the whole clip ends with the server cast. false = the cast is too short to fit a
    /// gesture (below <see cref="PlayerStateSpAtk.MinServerHitSeconds"/> after compensation).
    /// </summary>
    public static bool TryGestureSeconds(int serverCastMs, out float gestureSeconds)
    {
        gestureSeconds = (serverCastMs / 1000f) - PlayerStateSpAtk.HitTimeCompensationSeconds;
        return gestureSeconds >= PlayerStateSpAtk.MinServerHitSeconds;
    }

    /// <summary>One linear speed for the whole clip: the hit window centre lands on the server hit time.</summary>
    public static float HitWindowSpeed(float hitWindowCenterInClip, int serverCastMs)
    {
        return hitWindowCenterInClip / HitSeconds(serverCastMs);
    }

    /// <summary>Linear speed that fits the clip up to SwitchToIdle into <paramref name="gestureSeconds"/>.</summary>
    public static float GestureSpeed(float clipLength, float gestureSeconds)
    {
        return (PlayerStateSpAtk.SwitchToIdleNormalizedTime * clipLength) / gestureSeconds;
    }

    /// <summary>Wall time until SwitchToIdle at <paramref name="linearSpeed"/>.</summary>
    public static float WallSeconds(float clipLength, float linearSpeed)
    {
        return (PlayerStateSpAtk.SwitchToIdleNormalizedTime * clipLength) / Mathf.Max(0.01f, linearSpeed);
    }
}
