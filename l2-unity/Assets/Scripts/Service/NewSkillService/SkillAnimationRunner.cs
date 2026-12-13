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
    /// (<see cref="RunLifecycle"/>). The runner makes no decision about the skill. <paramref name="castHold"/> is the
    /// cast-channel hold this cast's MagicSkillUse opened (<see cref="MagicSkillUseDto.CastHold"/>).
    /// </summary>
    public Task Run(
        SkillExecutionPlan plan,
        int objectId,
        AnimChannel.Handle castHold,
        IAnimationManager animationManager,
        Action<SkillRunEnd, bool> onComplete = null)
    {
        if (plan == null)
            throw new ArgumentNullException(nameof(plan), "[SkillRun] no execution plan for objectId=" + objectId);

        if (Trace)
            UnityEngine.Debug.Log("[CastSync] ANIM.runStart objectId=" + objectId + " " + plan);
        return RunLifecycle(plan, objectId, castHold, animationManager, onComplete);
    }

    /// <summary>
    /// A cast whose skill data could not be planned (<paramref name="reason"/> = the resolver's error
    /// with skill id and data path). It leaves through the same single exit as a run: Broken, logged,
    /// the hold its own MagicSkillUse opened (<paramref name="castHold"/>) released if still current, the subscriber told once.
    /// </summary>
    public Task RunUnplannable(
        int objectId, string reason, AnimChannel.Handle castHold, Action<SkillRunEnd, bool> onComplete = null)
    {
        return RunUnplannableLifecycle(objectId, reason, castHold, onComplete);
    }
}
