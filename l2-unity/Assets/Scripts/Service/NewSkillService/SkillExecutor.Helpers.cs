using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    /// <summary>Physical skill: its plan (SpAtk combat phases) built from skillgrp data, then executed.</summary>
    public async Task ExecuteSkill(Entity entity, int skillId, int level, double hitTimeMs, AnimationCombo animationCombo, AnimationEventsBase actions)
    {
        if (entity == null || animationCombo == null) return;
        int objectId = entity.Identity.Id;

        SkillExecutionPlan plan = BuildPlanOrReportBroken(
            new SkillPlanRequest(skillId, level, SkillPlanKind.Physical, animationCombo.GetAnimCycle(), hitTimeMs),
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
        SkillExecutionPlan plan = BuildPlanOrReportBroken(
            new SkillPlanRequest(
                skill != null ? skill.Id : 0, skill != null ? skill.Level : 0, SkillPlanKind.Magic, cycle,
                skill != null ? skill.HitTime * 1000.0 : 0.0),
            objectId, actions);
        if (plan == null)
            return;
        await _animRunner.Run(plan, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    /// <summary>
    /// The plan of this cast, or null when the skill data is missing: the cast then ends Broken through
    /// the runner's single exit, which logs the resolver's error (skill id + data path).
    /// </summary>
    private SkillExecutionPlan BuildPlanOrReportBroken(in SkillPlanRequest request, int objectId, AnimationEventsBase actions)
    {
        try
        {
            return SkillExecutionPlanResolver.Build(request);
        }
        catch (ArgumentException missing)
        {
            // Same single exit as every run: Broken, logged with the resolver's message, the cast
            // channel MagicSkillUse opened is released, subscribers are told once.
            _ = _animRunner.RunUnplannable(objectId, missing.Message, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
            return null;
        }
    }

    private void OnAllAnimationFinish(AnimationEventsBase actions, SkillRunEnd end, bool ownsTrack)
    {
        OnAllAnimationFinished?.Invoke(actions, end, ownsTrack);
    }
}
