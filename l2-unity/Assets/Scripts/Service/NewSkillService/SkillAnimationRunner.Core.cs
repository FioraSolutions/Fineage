using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class SkillAnimationRunner
{
    /// <summary>
    /// Plays an override chain (physical skills, summon animations) under the cast channel this run
    /// takes. Every exit goes through <see cref="FinishRun"/> exactly once, so the channel hold is
    /// released once and the caller is told the run is over once — on Completed, Preempted,
    /// Cancelled and Broken alike.
    /// </summary>
    public async Task StartRunOverride(string[] cycle, int objectId, IAnimationManager animationManager, Action onComplete = null)
    {
        AnimChannel.Handle handle = TakeCastHandle(objectId);

        if (cycle == null)
        {
            FinishRun(RunEnd.Completed, handle, objectId, -1, "<no cycle>", onComplete);
            return;
        }

        float chainStartTime = Time.time;
        var validAnimations = new List<string>();
        for (int i = 0; i < cycle.Length; i++)
        {
            string animName = cycle[i];
            bool shouldSkip = ShouldSkipAnimation(animName);
            if (!shouldSkip)
            {
                validAnimations.Add(animName.Trim());
            }
        }

        string[] triggerPlan = BuildTriggerPlan(validAnimations.Count);
        Debug.Log(
            "[CastSync] ANIM.runStart objectId=" + objectId +
            " valid=" + string.Join(",", validAnimations) +
            " triggers=" + string.Join(",", triggerPlan));
        if (Trace)
        {
            Debug.Log(
                "[SUMMON_ANIM] plan objectId=" + objectId +
                " valid=" + string.Join(",", validAnimations) +
                " triggers=" + string.Join(",", triggerPlan) +
                " animations=" + (animationManager != null));
        }

        if (animationManager == null)
        {
            if (Trace)
            {
                Debug.Log("[SUMMON_ANIM] abort animations=null objectId=" + objectId);
                Trace = false;
            }
            FinishRun(RunEnd.Broken, handle, objectId, -1, "<no animation manager>", onComplete);
            return;
        }

        for (int logicalIndex = 0; logicalIndex < validAnimations.Count; logicalIndex++)
        {
            string overrideAnimName = validAnimations[logicalIndex];
            string triggerName = triggerPlan[logicalIndex];

            if (string.IsNullOrEmpty(triggerName))
            {
                // Debug.LogWarning($"[SkillRunOverride] SKIP objectId={objectId} logicalIdx={logicalIndex} override='{overrideAnimName}' reason=empty_trigger_name");
                continue;
            }

            // Debug.Log(
                // $"[SkillRunOverride] BEFORE await logicalIdx={logicalIndex} trigger='{triggerName}' override='{overrideAnimName}' " +
                // $"sinceChainStart={Time.time - chainStartTime:F3}s objectId={objectId}");
            Debug.Log(
                "[CastSync] ANIM.awaitPhase t=" + (Time.time - chainStartTime).ToString("F3") +
                " idx=" + logicalIndex +
                " trigger=" + triggerName +
                " override=" + overrideAnimName);
            PhaseAwaitResult phaseResult =
                await animationManager.AsyncPlayAnimationRaceOverrides(objectId, triggerName, overrideAnimName);
            Debug.Log(
                "[CastSync] ANIM.phaseDone t=" + (Time.time - chainStartTime).ToString("F3") +
                " trigger=" + triggerName +
                " result=" + phaseResult);
            if (Trace)
            {
                Debug.Log(
                    "[SUMMON_ANIM] phase objectId=" + objectId +
                    " trigger=" + triggerName +
                    " override=" + overrideAnimName +
                    " result=" + phaseResult);
            }

            if (phaseResult == PhaseAwaitResult.Completed)
            {
                continue;
            }

            if (Trace)
            {
                Trace = false;
            }

            FinishRun(
                phaseResult == PhaseAwaitResult.Cancelled ? RunEnd.Cancelled : RunEnd.Preempted,
                handle, objectId, logicalIndex, triggerName, onComplete);
            return;
        }

        if (Trace)
        {
            Debug.Log("[SUMMON_ANIM] chain complete objectId=" + objectId);
            Trace = false;
        }

        FinishRun(RunEnd.Completed, handle, objectId, validAnimations.Count, "<chain complete>", onComplete);
    }
}
