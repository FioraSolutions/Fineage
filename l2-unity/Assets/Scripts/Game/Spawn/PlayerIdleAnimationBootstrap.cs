using System;
using UnityEngine;

/// <summary>
/// Spawn-time player idle: rebind pooled animators and crossfade the same wait / atkwait pose
/// <see cref="NewIdleState"/> applies after movement stops (<see cref="Event.ARRIVED"/> /
/// <see cref="Event.ENTER_WORLD"/>).
/// </summary>
public static class PlayerIdleAnimationBootstrap
{
    public static void Apply(BaseAnimationController controller, Entity entity)
    {
        if (controller == null)
            throw new ArgumentNullException(nameof(controller));
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (entity.Identity == null)
        {
            throw new InvalidOperationException(
                "[PlayerIdle] entity has no Identity — the spawner must bind identity before player idle bootstrap.");
        }

        Animator animator = controller.GetAnimator();
        if (animator == null)
        {
            throw new InvalidOperationException(
                "[PlayerIdle] objectId=" + entity.Identity.Id + " entity=" + entity.name
                + " has no Animator — player prefab must carry an animation controller with an Animator.");
        }

        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.enabled = true;
        EntitySpawnShared.RequireCharacterAnimationAudioHandler(animator);
        AnimPlayback.RestoreAnimatorSpeed(animator);
        AnimPlayback.RestoreAnimatorSpeed(controller);

        int objectId = entity.Identity.Id;

        if (animator.runtimeAnimatorController != null && animator.gameObject.activeInHierarchy)
        {
            animator.Rebind();
            animator.Update(0f);
        }

        controller.Initialize();
        // RegisterAnimation wrote objectId before this bootstrap; every Rebind in Initialize (and cast
        // graph bind) resets animator parameters. Skill runs read objectId from the animator; zero leaves
        // casts unbound so the pawn stays in wait with no cast/SpAtk clip (#2522).
        if (controller is BaseAnimationController spawnBody)
            spawnBody.SetObjectId(objectId);
        else
            controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);
        AnimPlayback.RestoreAnimatorSpeed(controller);
        controller.SetPAtkSpeed(1f);

        IAnimationManager animations = ControllerPacketServices.Animations;
        if (animations == null)
        {
            throw new InvalidOperationException(
                "[PlayerIdle] IAnimationManager missing — ControllerPacketServices.Animations must be bound before player spawn idle bootstrap.");
        }

        if (animations.GetRegisteredController(objectId) == null)
        {
            throw new InvalidOperationException(
                "[PlayerIdle] objectId=" + objectId + " entity=" + entity.name
                + " is not registered in the animation roster — RegisterAnimation must run before idle bootstrap.");
        }

        string animationRequest = ResolveStandingAnimationRequest(entity);
        // Spawn idle enters wait_<weapon> / atkwait_<weapon> immediately: a CrossFade from the default wait_hand
        // (after Rebind) showed the unarmed pose with the weapon raised on the first rendered frame.
        animations.SnapAnimation(objectId, animationRequest);
        // Local hero: bind the motion graph at spawn so the first frame is weapon wait, not the graph default.
        // Remote users keep lazy graph bind (first Update / first cast) like pre–motion-snapshot spawn order.
        if (entity is PlayerEntity)
        {
            if (!MotionGraphAvatar.HasRecordedRig(animator))
                MotionGraphAvatar.Ensure(animator);
            controller.OnSpawnActivated();
        }
    }

    static string ResolveStandingAnimationRequest(Entity entity)
    {
        bool useAtkWait = false;
        PlayerEntity player = entity as PlayerEntity;
        if (player != null)
            useAtkWait = player.isAutoAttack;

        return useAtkWait ? AnimationNames.ATK_WAIT.ToString() : AnimationNames.WAIT.ToString();
    }
}