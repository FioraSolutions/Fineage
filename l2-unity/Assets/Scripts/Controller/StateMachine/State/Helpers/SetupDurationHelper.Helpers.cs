using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SetupDurationHelper
{
    public static void PlayPotionEffect(Entity entity, MagicSkillUseDto useSkill)
    {
        if (entity == null || useSkill == null)
            return;

        SkillVisualEffectDispatch.PlayIfKnown(entity, useSkill);
    }

    public static void FinishPotionUse(PlayerStateMachine stateMachine, Entity entity, MagicSkillUseDto useSkill)
    {
        PlayPotionEffect(entity, useSkill);
        if (stateMachine == null)
            return;

        bool inSkillState = stateMachine.State == PlayerState.MAGIC_SKILLS
            || stateMachine.State == PlayerState.PHYSICAL_SKILLS;
        if (!inSkillState)
            return;

        stateMachine.ChangeIntention(Intention.INTENTION_IDLE);
        if (IsPickupAnimationPlaying(stateMachine.GetObjectId()))
            return;

        stateMachine.NotifyEvent(Event.WAIT_RETURN);
    }

    public static float ResolveShotEventTime(IAnimationManager animations, int objectId, string[] orderedCycle)
    {
        if (orderedCycle == null || orderedCycle.Length == 0)
        {
            return 0f;
        }

        // For two-clip execution (CastEnd -> MagicShot), shoot event belongs to the second clip.
        string[] shotClips = orderedCycle.Length == 2 ? new[] { orderedCycle[1] } : orderedCycle;
        float shotEvent = animations.GetOverrideEventTimeByName(objectId, shotClips, "OnAnimationShoot");
        if (shotEvent <= 0f)
        {
            // MagicCastData then plans the release at the END of the last clip, so the body animation
            // ends together with the release instead of playing its follow-through.
            Debug.LogWarning(
                "[CastSync] no AttackShot time for objectId=" + objectId +
                " clips=[" + string.Join(",", shotClips) + "]: release planned at the end of the last clip");
        }

        return shotEvent;
    }

    /// <summary>
    /// Flight of the skill's bolt (ms). A self cast has nothing flying; otherwise the authored usk flying time —
    /// the target's position is not an input (it never was: the old Transform argument only fed the self check).
    /// </summary>
    public static float ResolveMagicFlightTimeMs(int skillId, int skillLevel, bool selfCast)
    {
        if (selfCast)
            return 0f;

        return SkillVisualRuntime.FlightSeconds(skillId, skillLevel) * 1000f;
    }
}
