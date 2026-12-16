using System;

using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public partial class AnimationManager : BaseAnimationManager , IAnimationManager
{
    public void PlayMotionClip(IAnimationController controller, AnimationClip clip)
    {
        if (controller == null)
        {
            throw new InvalidOperationException(
                "[AnimationManager] PlayMotionClip missing IAnimationController — the motion was not played.");
        }

        if (clip == null)
        {
            throw new InvalidOperationException(
                "[AnimationManager] PlayMotionClip missing AnimationClip — the motion was not played.");
        }

        BaseAnimationController body = controller as BaseAnimationController;
        if (body == null || !body.TryPlayOneShot(clip))
        {
            throw new InvalidOperationException(
                "[AnimationManager] PlayMotionClip could not play '" + clip.name +
                "' on the shared motion graph.");
        }
    }

    private void HandleAtkWaitCrossFade(
        int objectId,
        IAnimationController controller,
        string atkWaitStateName)
    {
        DesableLastPlayerAnimationElseTrue(objectId, controller);
        SetRecentName(objectId, atkWaitStateName);

        // Leave attack playback rate so atkwait does not stay frozen at last swing speed.
        AnimPlayback.PrepareGesture(controller);

        // Always CrossFade — even if animator already in atkwait (stale transition / same pose).
        // Dual jatk often still mid-clip when wall cycle ends — longer blend softens the cut.
        float duration = LocomotionCrossFadeSettings.ResolveDuration(atkWaitStateName, controller);
        controller.CrossFadeInFixedTime(atkWaitStateName, duration);
        // WaitReturnLog.Play(objectId, atkWaitStateName);
    }

    public void PlayAnimationTrigger(int objectId, string animationName)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        Entity entity = GetEntity(objectId);
        if (controller == null)
            return;

        string triggerName = GetFinalNameAnim(objectId , animationName);
        DesableLastPlayerAnimationElseTrue(objectId, controller);

        // Basic melee (jatk*) and SpAtk* → CrossFade; MagicShot/Cast stay on Trigger.
        // A missing combat clip is already logged. Do not fall through to the trigger:
        // Player_Basic's default transition is SpAtk01_1HS (the dagger swing).
        if (TryPlayCombatCrossFade(objectId, controller, entity, triggerName))
            return;

        if (SkillAnimationResolver.IsCombatBodyState(triggerName))
            return;

        controller.ToggleAnimationTrigger(triggerName);
        SetRecentName(objectId, triggerName);
        // Debug.Log($"AnimationManager> start trigger name player  {(entity != null ? entity.name : objectId.ToString())} animation {triggerName}");
    }

    private bool TryPlayCombatCrossFade(
        int objectId,
        IAnimationController controller,
        Entity entity,
        string resolvedStateName,
        CombatPhaseResolution? preparedPhase = null)
    {
        CombatPhaseResolution phase;
        int skillId = entity != null && entity.GetMagicCastData() != null
            ? entity.GetMagicCastData().SkillId
            : 0;
        SkillAnimationResolver.SetActiveSkill(skillId);

        if (preparedPhase.HasValue)
        {
            // The await side already resolved this phase; play exactly that object so the state
            // and the finish name cannot come from two different resolutions (#2150).
            phase = preparedPhase.Value;
        }
        else
        {
            string stateName = null;
            if (!PlayerBasicAttackAnim.TryResolve(resolvedStateName, out stateName) &&
                !PlayerSpAtkAnim.TryResolve(resolvedStateName, out stateName))
            {
                return false;
            }

            string raceName = controller != null ? controller.GetAnimatorName() : null;
            phase = SkillAnimationResolver.ResolveCombatPhase(
                stateName,
                raceName,
                skillId,
                s => HasCombatState(controller, s),
                _skillAnimationMisses);
        }

        if (phase.IsUnplayable)
        {
            // The original client authored no take for this body/weapon. ResolveCombatPhase already
            // logged skillId / phase / race / expected clip: play nothing, substitute nothing, and
            // never fall through to the Player_Basic default swing.
            return false;
        }

        // Unresolved means no collapse applies (a state the template already owns, a bare trigger, or
        // a name the resolver does not own): keep the state as resolved and let the normal path run.
        if (TryPlaySpAtkOverrideClip(objectId, controller, phase))
            return true;

        SetRecentName(objectId, phase.StateName);
        float fade = LocomotionCrossFadeSettings.FixedDuration;
        PlayerBasicAttackCrossFade.TryPlay(controller, phase.StateName, fade);
        // Debug.Log(
            // $"AnimationManager> start crossfade {family} player {entity.name} " +
            // $"state={phase.StateName} duration={fade:F3}s");
        return true;
    }

    bool TryPlaySpAtkOverrideClip(
        int objectId,
        IAnimationController controller,
        CombatPhaseResolution phase)
    {
        string phaseStateName = phase.StateName;
        if (controller == null ||
            string.IsNullOrEmpty(phaseStateName) ||
            phaseStateName.IndexOf("SpAtk", System.StringComparison.Ordinal) != 0)
        {
            return false;
        }

        if (phase.Clip == null)
            return false;

        BaseAnimationController castBody = controller as BaseAnimationController;
        if (castBody == null || !castBody.TryPlaySpAtkCombat(phase.Clip, phaseStateName))
            return false;

        SetRecentName(objectId, phaseStateName);
        return true;
    }

    public SkillBodyProfile BodyProfileOf(int objectId)
    {
        RequirePlanBody(objectId, out _);
        return BodyProfileOf(objectId, GetSpAtkEquipAnimName(objectId));
    }

    /// <summary>
    /// The combat body of the registered pawn with SpAtk weapon suffix <paramref name="spAtkWeaponToken"/>
    /// (production: <see cref="BaseAnimationManager.GetSpAtkEquipAnimName"/> of the pawn's equipped weapon).
    /// </summary>
    public SkillBodyProfile BodyProfileOf(int objectId, string spAtkWeaponToken)
    {
        IAnimationController controller = RequirePlanBody(objectId, out EntityHandle pawn);
        if (string.IsNullOrEmpty(spAtkWeaponToken))
            throw new ArgumentException(
                "[SkillPlan] objectId=" + objectId + ": no SpAtk weapon token for the body profile", nameof(spAtkWeaponToken));

        string race = controller.GetAnimatorName();
        return new SkillBodyProfile(
            pawn,
            race,
            spAtkWeaponToken,
            s => HasCombatState(controller, s),
            s => SkillAnimationDatabase.GetSpAtkCombatClip(s, race),
            _skillAnimationMisses);
    }

    IAnimationController RequirePlanBody(int objectId, out EntityHandle pawn)
    {
        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
        {
            throw new InvalidOperationException(
                "[SkillPlan] objectId=" + objectId +
                " has no registered animation body (AnimationManager.RegisterController): its combat phases cannot be planned");
        }

        if (!TryGetEntityHandle(objectId, out pawn))
        {
            throw new InvalidOperationException(
                "[SkillPlan] objectId=" + objectId + " has a controller but no pawn generation (AnimationManager.RegisterController)");
        }

        return controller;
    }

    static bool HasCombatState(IAnimationController controller, string stateName)
    {
        Animator animator = controller != null ? controller.GetAnimator() : null;
        return animator != null && animator.HasState(0, Animator.StringToHash(stateName));
    }
}
