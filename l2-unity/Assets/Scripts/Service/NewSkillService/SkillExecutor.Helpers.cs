using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    /// <summary>Physical skill: its plan (SpAtk combat phases) built from skillgrp data, then executed.</summary>
    public async Task ExecuteSkill(Entity entity, int skillId, int level, AnimationCombo animationCombo, AnimationEventsBase actions)
    {
        if (entity == null || animationCombo == null) return;
        int objectId = entity.Identity.Id;

        SkillExecutionPlan plan = await BuildPlanOrReportBroken(
            new SkillPlanRequest(skillId, level, SkillPlanKind.Physical, animationCombo.GetAnimCycle()),
            objectId, actions);
        if (plan == null)
            return;
        await _animRunner.Run(plan, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    public async Task ExecuteSkillOverride(Skillgrp skill, Entity entity, AnimationCombo animationCombo, AnimationEventsBase actions)
    {
        if (entity == null || animationCombo == null) return;
        int objectId = entity.Identity.Id;

        if (skill != null)
        {
            MagicCastData cast = entity.GetMagicCastData();
            ShotOrbDebug.Log(
                "[ShotOrb] ExecuteOverride PlayEffect skill=" + skill.Id +
                " entity=" + entity.name +
                " cast=" + (cast != null) +
                " shoot=" + (cast != null ? cast.serverTimeToShoot.ToString("0.###") : "-") +
                " targetId=" + (cast != null ? cast.TargetObjectId.ToString() : "-"));
            SkillVisualEffectDispatch.PlayFromSkill(entity, skill, cast, animationCombo);
        }

        string[] cycle = animationCombo.GetAnimCycle();
        SkillAnimationRunner.Trace = skill != null && skill.Id == 2046;
        if (SkillAnimationRunner.Trace)
        {
            Debug.Log(
                "[SUMMON_ANIM] ExecuteOverride objectId=" + objectId +
                " anim=" + skill.Animation +
                " isMagic=" + skill.IsMagic +
                " hitGrp=" + skill.HitTime +
                " cycle=" + (cycle == null ? "null" : string.Join(",", cycle)) +
                " runner=" + (_animRunner != null) +
                " animations=" + (Animations != null));
        }
        SkillExecutionPlan plan = await BuildPlanOrReportBroken(
            new SkillPlanRequest(
                skill != null ? skill.Id : 0, skill != null ? skill.Level : 0, SkillPlanKind.Magic, cycle),
            objectId, actions);
        if (plan == null)
            return;
        await _animRunner.Run(plan, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    /// <summary>
    /// The plan of this cast, or null when it cannot be built. ANY failure of the resolver (missing
    /// skill data, a slot without a completion event, an unexpected exception) ends the cast Broken
    /// through the runner's single exit — awaited, so nothing is dropped: it logs the error (skill id +
    /// data path), releases the cast channel MagicSkillUse opened and tells the subscribers once.
    /// </summary>
    private async Task<SkillExecutionPlan> BuildPlanOrReportBroken(SkillPlanRequest request, int objectId, AnimationEventsBase actions)
    {
        SkillExecutionPlan plan;
        try
        {
            plan = SkillExecutionPlanResolver.Build(request);
        }
        catch (Exception failure)
        {
            await _animRunner.RunUnplannable(
                objectId,
                failure.GetType().Name + ": " + failure.Message,
                (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
            return null;
        }

        return plan;
    }

    private void OnAllAnimationFinish(AnimationEventsBase actions, SkillRunEnd end, bool ownsTrack)
    {
        OnAllAnimationFinished?.Invoke(actions, end, ownsTrack);
    }
}
