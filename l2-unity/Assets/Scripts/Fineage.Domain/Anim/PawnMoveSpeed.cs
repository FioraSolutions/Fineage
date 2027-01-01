using UnityEngine;

/// <summary>
/// One apply for the wire's live run/walk speed.
/// <see cref="Stats.BaseRunSpeed"/> is the template GroundSpeed the clip was authored at.
/// A later packet on the same template (Dash, weight, walk/run) updates the live speed only,
/// so locomotion playback stays current/authored. A class change is a new template.
/// A missing speed is left unset; callers log it. Nothing here invents 120.
/// </summary>
public static class PawnMoveSpeed
{
    /// <summary>
    /// Mobius move multipliers update <see cref="Stats.RunRealSpeed"/> before a template
    /// <see cref="Stats.BaseRunSpeed"/> is set (summon follow, late NpcInfo fields). Locomotion
    /// rate needs authored GroundSpeed; mirror <see cref="Apply"/> seeding without touching live speed.
    /// </summary>
    public static void EnsureAuthoredTemplateFromLive(Stats stats)
    {
        if (stats == null)
            return;
        if (stats.BaseRunSpeed <= 0 && stats.RunRealSpeed > 0.001f)
            stats.BaseRunSpeed = Mathf.RoundToInt(stats.RunRealSpeed);
        if (stats.BaseWalkingSpeed <= 0 && stats.WalkRealSpeed > 0.001f)
            stats.BaseWalkingSpeed = Mathf.RoundToInt(stats.WalkRealSpeed);
    }

    public static void Apply(Stats stats, float liveRun, float liveWalk, bool templateChanged)
    {
        if (stats == null)
            return;

        if (liveRun > 0.001f)
        {
            if (templateChanged || stats.BaseRunSpeed <= 0)
                stats.BaseRunSpeed = Mathf.RoundToInt(liveRun);
            stats.RunRealSpeed = liveRun;
            stats.Speed = Mathf.RoundToInt(liveRun);
        }

        if (liveWalk > 0.001f)
        {
            if (templateChanged || stats.BaseWalkingSpeed <= 0)
                stats.BaseWalkingSpeed = Mathf.RoundToInt(liveWalk);
            stats.WalkRealSpeed = liveWalk;
        }
    }
}
