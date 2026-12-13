using System;
using System.Threading.Tasks;

public partial class SkillAnimationRunner
{
    /// <summary>Wolf Collar 2046: log why the cast clips do not start.</summary>
    public static bool Trace;

    /// <summary>
    /// Executes one cast's <see cref="SkillExecutionPlan"/> (built by
    /// <see cref="SkillExecutionPlanResolver"/>): every phase through
    /// <see cref="IAnimationManager.AsyncPlayPlannedPhase"/> under the run's track lease, one exit
    /// (<see cref="RunLifecycle"/>). The runner makes no decision about the skill. The run plays under the hold
    /// its plan is bound to (<see cref="SkillExecutionPlan.CastHold"/>, the hold this cast's MagicSkillUse opened): there is
    /// no separate hold argument a caller could fill with another cast's hold.
    /// </summary>
    public Task Run(
        SkillExecutionPlan plan,
        int objectId,
        IAnimationManager animationManager,
        Action<SkillRunEnd, bool> onComplete = null)
    {
        if (plan == null)
            throw new ArgumentNullException(nameof(plan), "[SkillRun] no execution plan for objectId=" + objectId);

        if (Trace)
            UnityEngine.Debug.Log("[CastSync] ANIM.runStart objectId=" + objectId + " " + plan);
        return RunLifecycle(plan, objectId, animationManager, onComplete);
    }

    /// <summary>
    /// A cast whose skill data could not be planned (<paramref name="reason"/> = the resolver's error
    /// with skill id and data path). It leaves through the same single exit as a run: Broken, logged,
    /// the hold its own MagicSkillUse (<paramref name="magic"/>) opened released if still current, the subscriber told once.
    /// <paramref name="magic"/> is null only when the caller had no MagicSkillUse at all: then no hold was opened.
    /// </summary>
    public Task RunUnplannable(
        int objectId, string reason, MagicSkillUseDto magic, Action<SkillRunEnd, bool> onComplete = null)
    {
        return RunUnplannableLifecycle(objectId, reason, magic, onComplete);
    }
}
