using System;

/// <summary>
/// Crossfade durations for skill-run entry and exit (#2291). Durations come from AnimTween / locomotion
/// tables; a missing table is a defect named with the skill id.
/// </summary>
public static class SkillRunBlend
{
    const float RetailBlendChangeTime = 0.25f;

    public static void RequireAnimTweenTable(int skillId)
    {
        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table == null || table.Count == 0)
        {
            throw new InvalidOperationException(
                "[SkillRun] skill=" + skillId +
                " AnimTween table is not loaded (StreamingAssets/Data/Meta/AnimTween.txt)");
        }
    }

    /// <summary>Idle/stance → first combat phase (jatk / SpAtk on the animator graph).</summary>
    public static float ResolveCombatEntrySeconds(int skillId, string stateName, IAnimationController controller)
    {
        RequireAnimTweenTable(skillId);
        if (string.IsNullOrEmpty(stateName))
        {
            throw new InvalidOperationException(
                "[SkillRun] skill=" + skillId + " combat entry has no state name");
        }

        return LocomotionCrossFadeSettings.ResolveDuration(stateName, controller);
    }

    /// <summary>Cast playable overlay: idle → override / SpAtk clip.</summary>
    public static float ResolveCastClipEntrySeconds(int skillId, string sequence)
    {
        RequireAnimTweenTable(skillId);
        if (string.IsNullOrEmpty(sequence))
        {
            throw new InvalidOperationException(
                "[SkillRun] skill=" + skillId + " cast entry has no sequence name");
        }

        if (TablePacketServices.AnimTweens.TryGetTween(sequence, out float tween) && tween > 0f)
        {
            return tween;
        }

        return RetailBlendChangeTime;
    }

    /// <summary>Skill-end → wait / atkwait (also used to blend out the cast graph overlay).</summary>
    public static float ResolveStanceExitSeconds(int skillId, string stanceState, IAnimationController controller)
    {
        RequireAnimTweenTable(skillId);
        if (string.IsNullOrEmpty(stanceState))
        {
            throw new InvalidOperationException(
                "[SkillRun] skill=" + skillId + " stance exit has no locomotion state");
        }

        float duration = LocomotionCrossFadeSettings.ResolveDuration(stanceState, controller);
        if (duration <= 0f)
        {
            throw new InvalidOperationException(
                "[SkillRun] skill=" + skillId + " stance=" + stanceState +
                " has no crossfade duration in AnimTween");
        }

        return duration;
    }
}