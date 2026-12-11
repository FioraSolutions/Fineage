using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class SkillAnimationRunner
{
    /// <summary>
    /// Plays an override chain (magic casts, summon animations) through the race override slots.
    /// Same single lifecycle as <see cref="StartRun"/>: <see cref="RunLifecycle"/>.
    /// </summary>
    public Task StartRunOverride(string[] cycle, int objectId, IAnimationManager animationManager, Action<SkillRunEnd, bool> onComplete = null)
    {
        List<RunPhase> phases = null;
        if (cycle != null)
        {
            var validAnimations = new List<string>();
            for (int i = 0; i < cycle.Length; i++)
            {
                if (!ShouldSkipAnimation(cycle[i]))
                    validAnimations.Add(cycle[i].Trim());
            }

            string[] triggerPlan = BuildTriggerPlan(validAnimations.Count);
            Debug.Log(
                "[CastSync] ANIM.runStart objectId=" + objectId +
                " valid=" + string.Join(",", validAnimations) +
                " triggers=" + string.Join(",", triggerPlan));

            phases = new List<RunPhase>(validAnimations.Count);
            for (int i = 0; i < validAnimations.Count; i++)
            {
                string overrideAnimName = validAnimations[i];
                string triggerName = triggerPlan[i];
                phases.Add(new RunPhase(
                    triggerName + "/" + overrideAnimName,
                    (animations, id, runId, phaseId) =>
                        animations.AsyncPlayAnimationRaceOverrides(id, triggerName, overrideAnimName, runId, phaseId)));
            }
        }

        return RunLifecycle(phases, objectId, animationManager, onComplete);
    }
}
