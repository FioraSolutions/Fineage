using UnityEngine;

public partial class AnimationManager
{
    /// <summary>Locomotion stance after a skill run: wait vs atkwait from combat stance flag.</summary>
    public string ResolveSkillRunStanceState(int objectId)
    {
        Entity entity = GetEntity(objectId);
        if (SkillRunPresentationPolicy.UsesMonsterSkillRunStanceExit(entity))
        {
            bool atkWait = entity.InCombat;
            return atkWait ? MonsterAnim.AtkWait : MonsterAnim.Wait;
        }

        bool playerAtkWait = entity is PlayerEntity player && player.isAutoAttack;
        string logical = playerAtkWait ? AnimationNames.ATK_WAIT.ToString() : AnimationNames.WAIT.ToString();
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
        Entity entity = GetEntity(objectId);
        bool monsterStanceExit = SkillRunPresentationPolicy.UsesMonsterSkillRunStanceExit(entity);
        if (body != null && !monsterStanceExit && body.IsMotionGraphBound && body.IsCastClipActive)
        {
            body.CrossFadeInFixedTime(stance, duration);
            body.BlendOutCastClip(duration);
            SetRecentName(objectId, stance);
            return;
        }

        if (monsterStanceExit)
        {
            PlayCreatureAnimation(objectId, stance, duration);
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