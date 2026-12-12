using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    /// <summary>
    /// The one entry of every skill cast (skill-flow step 4): magic, self buffs and physical SpAtk skills.
    /// The plan (phases + launch/end timing from the server's MagicSkillUse) is built once; its timing is the only
    /// input of the pawn's <see cref="MagicCastData"/>; the runner executes the phases. A cast that cannot be
    /// planned (missing skillgrp row, combo, clip data, animation manager) ends Broken with the skill id and path.
    /// </summary>
    public async Task ExecuteCast(MagicSkillUseDto magic, Entity entity, SkillPlanKind kind, AnimationCombo phaseCombo, AnimationEventsBase actions)
    {
        if (entity == null || entity.Identity == null || magic == null || phaseCombo == null) return;
        int objectId = entity.Identity.Id;

        string[] cycle = phaseCombo.GetAnimCycle();
        SkillExecutionPlan plan = await BuildPlanOrReportBroken(
            () => new SkillPlanRequest(
                magic.SkillId, magic.SkillLvl, kind, cycle,
                SkillPlanTimingResolver.Build(magic, entity, Animations)),
            objectId, actions);
        if (plan == null)
            return;

        entity.ApplyCastTiming(plan.SkillId, plan.Timing);
        SkillAnimationRunner.Trace = plan.SkillId == 2046;
        if (SkillAnimationRunner.Trace)
            Debug.Log("[SUMMON_ANIM] ExecuteCast objectId=" + objectId + " plan=" + plan + " timing=" + plan.Timing);

        if (plan.Kind == SkillPlanKind.Magic)
        {
            Skillgrp skill = magic.SkillGrp ?? TablePacketServices.SkillGrps?.GetSkill(magic.SkillId, magic.SkillLvl);
            MagicCastData cast = entity.GetMagicCastData();
            ShotOrbDebug.Log(
                "[ShotOrb] ExecuteCast PlayEffect skill=" + plan.SkillId +
                " entity=" + entity.name +
                " shoot=" + cast.serverTimeToShoot.ToString("0.###") +
                " targetId=" + cast.TargetObjectId);
            SkillVisualEffectDispatch.PlayFromSkill(entity, skill, cast, phaseCombo);
        }

        await _animRunner.Run(plan, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    /// <summary>
    /// The plan of this cast, or null when it cannot be built. ANY failure of the resolver (missing
    /// skill data, a slot without a completion event, an unexpected exception) ends the cast Broken
    /// through the runner's single exit — awaited, so nothing is dropped: it logs the error (skill id +
    /// data path), releases the cast channel MagicSkillUse opened and tells the subscribers once.
    /// </summary>
    private async Task<SkillExecutionPlan> BuildPlanOrReportBroken(Func<SkillPlanRequest> request, int objectId, AnimationEventsBase actions)
    {
        SkillExecutionPlan plan;
        try
        {
            plan = SkillExecutionPlanResolver.Build(request());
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
