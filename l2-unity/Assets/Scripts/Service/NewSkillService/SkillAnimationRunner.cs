using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class SkillAnimationRunner
{
    private const string CAST_TRIGGER_MID_OVERRIDE = "CastMid";
    private const string CAST_TRIGGER_END_OVERRIDE = "CastEnd";
    private const string CAST_TRIGGER_SHOT_OVERRIDE = "MagicShot";
    private const string CAST_TRIGGER_END_2P = "CastEnd2P";
    private const string CAST_TRIGGER_SHOT_2P = "MagicShot2P";
    private const string NONE_ANIMATION_NAME = "none";

    /// <summary>Wolf Collar 2046: log why the cast clips do not start.</summary>
    public static bool Trace;

    /// <summary>
    /// Plays a cycle as plain triggers (physical skills). Same single lifecycle as
    /// <see cref="StartRunOverride"/>: <see cref="RunLifecycle"/>.
    /// </summary>
    public Task StartRun(
        string[] cycle,
        int objectId,
        IAnimationManager animationManager,
        Action<SkillRunEnd, bool> onComplete = null)
    {
        List<RunPhase> phases = null;
        if (cycle != null)
        {
            phases = new List<RunPhase>(cycle.Length);
            for (int i = 0; i < cycle.Length; i++)
            {
                if (ShouldSkipAnimation(cycle[i]))
                    continue;

                string trigger = cycle[i].Trim() + "_";
                phases.Add(new RunPhase(
                    trigger,
                    (animations, id, runId, phaseId) => animations.AsyncPlayAnimationTrigger(id, trigger, runId, phaseId)));
            }
        }

        return RunLifecycle(phases, objectId, animationManager, onComplete);
    }
}
