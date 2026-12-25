using UnityEngine;

public partial class AnimationManager
{
    /// <summary>Locomotion stance after a skill run: wait vs atkwait from combat stance flag.</summary>
    public string ResolveSkillRunStanceState(int objectId)
    {
        Entity entity = GetEntity(objectId);
        bool atkWait = entity is PlayerEntity player && player.isAutoAttack;
        string logical = atkWait ? AnimationNames.ATK_WAIT.ToString() : AnimationNames.WAIT.ToString();
        return GetFinalNameAnim(objectId, logical);
    }

    /// <summary>
    /// The one skill-run exit presentation (#2291): blend out the cast overlay and CrossFade the pawn
    /// into wait/atkwait when the run still owned the track. Preempted runs never call this.
    /// </summary>
    public void CompleteSkillRunPresentation(int objectId, SkillExecutionPlan plan, SkillRunEnd end)
    {
        if (end == SkillRunEnd.Preempted || end == SkillRunEnd.Moved || plan == null)
        {
            return;
        }

        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
        {
            return;
        }

        if (EntityActionSkill.IsLocalPlayer(objectId))
        {
            return;
        }

        string stance = ResolveSkillRunStanceState(objectId);
        if (string.IsNullOrEmpty(stance))
        {
            return;
        }

        float duration = SkillRunBlend.ResolveStanceExitSeconds(plan.SkillId, stance, controller);
        BaseAnimationController body = controller as BaseAnimationController;
        if (body != null && body.IsMotionGraphBound && body.IsCastClipActive)
        {
            body.CrossFadeInFixedTime(stance, duration);
            body.BlendOutCastClip(duration);
            SetRecentName(objectId, stance);
            return;
        }

        if (PlayerLocomotionAnim.TryResolve(stance, out string locoState, out PlayerLocomotionFamily family))
        {
            if (family == PlayerLocomotionFamily.AtkWait)
            {
                HandleAtkWaitCrossFade(objectId, controller, locoState);
            }
            else
            {
                DesableLastPlayerAnimationElseTrue(objectId, controller);
                SetRecentName(objectId, locoState);
                PlayerLocomotionCrossFade.TryPlay(controller, locoState, duration);
            }

            return;
        }

        PlayCreatureAnimation(objectId, stance, duration);
    }
}