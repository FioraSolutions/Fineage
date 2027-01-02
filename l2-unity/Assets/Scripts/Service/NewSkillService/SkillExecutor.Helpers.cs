using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    /// <summary>
    /// The one entry of every skill cast (skill-flow step 4): magic, self buffs, physical SpAtk skills and casts
    /// without a body animation. The plan (phases + their launch/end timing from the server's MagicSkillUse) is built
    /// once; its timing is the only input of the pawn's <see cref="MagicCastData"/>; the runner executes the phases.
    /// Returns the plan, or null when the cast could not be planned — then it already ended Broken through the
    /// runner's single exit (logged with skill id + data path, cast channel released, subscribers told once).
    /// <paramref name="run"/> completes when the run (or the Broken exit) is over.
    /// </summary>
    public SkillExecutionPlan ExecuteCast(
        MagicSkillUseDto magic, Entity entity, SkillPlanKind kind, AnimationCombo phaseCombo,
        AnimationEventsBase actions, out Task run)
    {
        if (entity == null || entity.Identity == null)
        {
            // No pawn id: there is no channel and no subscriber run to end. A caller bug, reported loudly.
            Debug.LogError(
                "[SkillRun] cast without a caster identity skill=" + (magic != null ? magic.SkillId : 0) +
                " kind=" + kind + " entity=" + (entity != null ? entity.name : "null"));
            run = Task.CompletedTask;
            return null;
        }

        if (_animRunner == null)
        {
            // Not injected/initialised: nothing can run or release the cast channel. Explicit error, subscribers told Broken.
            Debug.LogError(
                "[SkillRun] SkillExecutor has no SkillAnimationRunner (Awake not run?) skill=" +
                (magic != null ? magic.SkillId : 0) + " kind=" + kind + " objectId=" + entity.Identity.Id);
            OnAllAnimationFinish(actions, SkillRunEnd.Broken, false, entity.Identity.Id, magic != null ? magic.SkillId : 0);
            run = Task.CompletedTask;
            return null;
        }

        int objectId = entity.Identity.Id;
        if (magic == null)
        {
            // No MagicSkillUse: no cast opened a hold, so there is none to hand over. Named exit, never a plan build
            // that throws into the broken path with a conditional hold.
            run = _animRunner.RunUnplannable(
                objectId,
                "ArgumentNullException: cast objectId=" + objectId + " without MagicSkillUse",
                null,
                (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack, objectId, 0));
            return null;
        }

        SkillExecutionPlan plan = BuildPlanOrReportBroken(
            () =>
            {
                if (phaseCombo == null)
                    throw new ArgumentNullException(nameof(phaseCombo),
                        "skill=" + magic.SkillId + " lv=" + magic.SkillLvl +
                        " no AnimationCombo (skillgrp.animation → AnimationCombo.anim_name)");
                return SkillExecutionPlanResolver.Build(new SkillPlanRequest(
                    magic.SkillId, magic.SkillLvl, kind, phaseCombo.GetAnimCycle(),
                    phases => SkillPlanTimingResolver.Build(magic, entity, Animations, phases),
                    () => Animations.BodyProfileOf(objectId)));
            },
            objectId, magic, actions, out Task broken);
        if (plan == null)
        {
            run = broken;
            return null;
        }

        entity.ApplyCastTiming(
            plan.SkillId,
            plan.Timing,
            SkillTimelinePlanResolver.PlanBooksAnimationContact(plan));
        // Session Start (in OnCastPlanned) runs ISkillVisualDirector after MagicCastData reflects this plan timing.
        ulong castGeneration = SkillCastPipelinePacketServices.Pipeline.OnCastPlanned(entity, magic, plan);
        // Everything after the session started is covered: an exception or a run that never reports its end must not
        // leave this cast's context, lease or hold behind (#2870 review).
        bool runStarted = false;
        bool runEndReported = false;
        try
        {
            // The session opens and binds the cast hold inside OnCastPlanned: read it AFTER, so the run adopts this cast's
            // own hold and releases it at its single exit (FinishRun). Read before, it was the default ownerless handle and
            // the run released nothing, leaving AnimChannel.Cast held and socials blocked (#2870).
            AnimChannel.Handle castHold = magic.CastHold;
            if (plan.Phases.Count > 0)
            {
                MagicCastData cast = entity.GetMagicCastData();
                ShotOrbDebug.Log(
                    "[ShotOrb] ExecuteCast visuals session skill=" + plan.SkillId +
                    " kind=" + plan.Kind +
                    " entity=" + entity.name +
                    " cast=" + (cast != null) +
                    " shoot=" + (cast != null ? cast.serverTimeToShoot.ToString("0.###") : "-") +
                    " flight=" + (cast != null ? cast.FlightTime.ToString("0.###") : "-") +
                    " targetId=" + (cast != null ? cast.TargetObjectId.ToString() : "-"));
            }

            plan = plan.WithCastHold(castHold);
            run = _animRunner.Run(plan, objectId, Animations, (end, ownsTrack) =>
            {
                runEndReported = true;
                OnAllAnimationFinish(actions, end, ownsTrack, objectId, plan.SkillId, castGeneration);
            });
            runStarted = run != null;
            // A run that is already over when Run returns (empty plan, refused plan, missing controller: Broken) has
            // reported its end through the callback. One that finished without reporting it can never report it later.
            if (runStarted && run.IsCompleted && !runEndReported)
                runStarted = false;
            return plan;
        }
        finally
        {
            // The run never started or ended without reporting: no run end will arrive, so the pipeline must not wait
            // for one (#2870).
            if (!runStarted && !runEndReported && castGeneration != 0)
                SkillCastPipelinePacketServices.Pipeline.NoteCastRunUnavailable(objectId, castGeneration);
        }
    }

    /// <summary>
    /// The plan of this cast, or null when it cannot be built. ANY failure of the build (missing
    /// skill data, a slot without a completion event, missing clip data, an unexpected exception) ends the cast
    /// Broken through the runner's single exit, synchronously: it logs the error (skill id + data path), releases
    /// the cast channel MagicSkillUse opened and tells the subscribers once.
    /// </summary>
    private SkillExecutionPlan BuildPlanOrReportBroken(
        Func<SkillExecutionPlan> build, int objectId, MagicSkillUseDto magic, AnimationEventsBase actions,
        out Task broken)
    {
        try
        {
            broken = null;
            return build();
        }
        catch (Exception failure)
        {
            broken = _animRunner.RunUnplannable(
                objectId,
                failure.GetType().Name + ": " + failure.Message,
                magic,
                (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack, objectId, magic.SkillId));
            return null;
        }
    }

    private void OnAllAnimationFinish(
        AnimationEventsBase actions, SkillRunEnd end, bool ownsTrack, int objectId, int skillId,
        ulong castGeneration = 0)
    {
        // Matched by the cast generation, never by caster alone: a preempted old run exiting late after a newer cast
        // started carries the old generation and cannot mark the newer cast as ended (#2870).
        if (objectId > 0 && skillId > 0 && castGeneration != 0)
            SkillCastPipelinePacketServices.Pipeline.OnCastRunEnded(objectId, castGeneration, skillId, end);

        OnAllAnimationFinished?.Invoke(actions, end, ownsTrack);
    }
}
