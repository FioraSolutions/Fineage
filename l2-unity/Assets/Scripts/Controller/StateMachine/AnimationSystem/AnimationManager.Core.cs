using System;

using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public partial class AnimationManager : BaseAnimationManager , IAnimationManager
{
    public static void LogAnimationShootFromAnimator(int objectId, string decision, string eventArg, string animatorDetail)
    {
        // Debug.Log(
            // "[ANIM_SHOOT_EVENT] " + decision +
            // $" objectId={objectId} eventArg='{eventArg}' {animatorDetail} " +
            // $"now={Time.time:F3}s frame={Time.frameCount}");
    }

    public static void Bind(AnimationManager manager)
    {
        if (manager != null)
            _instance = manager;
    }

    public static void Unbind() => _instance = null;

    public void PlayAnimation(int objectId , string animationName, bool disableTriggerAfterStart) =>
        PlayOrSnapAnimation(objectId, animationName, snap: false);

    /// <summary>
    /// Same resolution and guards as <see cref="PlayAnimation"/>, but the locomotion state (wait_/atkwait_/walk_/run_)
    /// is entered immediately with <see cref="IAnimationController.SnapToState"/> instead of a CrossFade from the
    /// current state. Used by the spawn idle bootstrap: after Rebind the pawn is in the default wait_hand, and a
    /// CrossFade from it showed the unarmed pose (weapon raised) on the first rendered frame.
    /// </summary>
    public void SnapAnimation(int objectId, string animationName) =>
        PlayOrSnapAnimation(objectId, animationName, snap: true);

    void PlayOrSnapAnimation(int objectId , string animationName, bool snap)
    {
        if (GetModel(objectId) == null)
            return;

        IAnimationController controller = GetRegisteredController(objectId);
        if (controller == null)
            return;

        if (PlayerStriderAnim.TryResolve(animationName, out bool mountRunning))
        {
            StriderRideService striderRide = AnimationPacketServices.StriderRide;
            if (striderRide != null)
                striderRide.SetMountGait(objectId, mountRunning);
            if (!PlayerLocomotionCrossFade.IsAlreadyPlaying(controller, PlayerStriderAnim.State))
            {
                DesableLastPlayerAnimationElseTrue(objectId, controller);
                PlayerLocomotionCrossFade.TryPlay(controller, PlayerStriderAnim.State, 0.12f);
            }
            SetRecentName(objectId, PlayerStriderAnim.State);
            return;
        }

        Entity entityForWater = GetEntity(objectId);
        if (entityForWater?.Identity != null
            && entityForWater.Identity.InWater
            && PlayerSwimAnim.TryResolveRequest(animationName, out string swimState, out bool swimLocomotion))
        {
            if (swimLocomotion)
            {
                if (PlayerLocomotionCrossFade.ShouldSkip(controller, swimState, GetCurrentAnimationName(objectId)))
                {
                    SetRecentName(objectId, swimState);
                    return;
                }

                DesableLastPlayerAnimationElseTrue(objectId, controller);
                SetRecentName(objectId, swimState);
                LocomotionRates.Refresh(GetModel(objectId).GetActor());
                float fadeDuration = LocomotionCrossFadeSettings.ResolveDuration(swimState, controller);
                PlayerLocomotionCrossFade.TryPlay(controller, swimState, fadeDuration);
                return;
            }

            PlayExactAnimatorState(objectId, swimState);
            return;
        }

        // Bare names without weapon suffix (death / rebirth) — before GetFinalNameAnim appends _1HS etc.
        if (PlayerDeathAnim.TryResolve(animationName, out string bareStateName))
        {
            PlayExactAnimatorState(objectId, bareStateName);
            return;
        }

        // Fake Death (Mobius _isFakeDeath) is a terminal pose: a latched wait/atkwait/walk CrossFade must not stand
        // the pawn up until the zone sends WT_STOP_FAKEDEATH. Only death/rebirth may override it.
        if (EntityActionVisual.IsFakeDeathPoseHeld(objectId))
            return;

        string finalAnimName = GetFinalNameAnim(objectId , animationName );

        Entity entity = entityForWater ?? GetEntity(objectId);

        if (entity?.Identity != null
            && entity.Identity.InWater
            && PlayerSwimAnim.TryResolveRequest(finalAnimName, out string swimLocoState, out bool swimLoco))
        {
            if (swimLoco)
            {
                if (EntityActionVisual.IsSitPoseHeld(objectId))
                    return;

                if (snap)
                {
                    DesableLastPlayerAnimationElseTrue(objectId, controller);
                    SetRecentName(objectId, swimLocoState);
                    LocomotionRates.Refresh(GetModel(objectId).GetActor());
                    controller.SnapToState(UnityEngine.Animator.StringToHash(swimLocoState));
                    return;
                }

                if (PlayerLocomotionCrossFade.ShouldSkip(controller, swimLocoState, GetCurrentAnimationName(objectId)))
                {
                    SetRecentName(objectId, swimLocoState);
                    return;
                }

                DesableLastPlayerAnimationElseTrue(objectId, controller);
                SetRecentName(objectId, swimLocoState);
                LocomotionRates.Refresh(GetModel(objectId).GetActor());
                float swimFade = LocomotionCrossFadeSettings.ResolveDuration(swimLocoState, controller);
                PlayerLocomotionCrossFade.TryPlay(controller, swimLocoState, swimFade);
                return;
            }
        }

        // Locomotion: wait_/walk_/run_/atkwait_* → CrossFadeInFixedTime (bool graph bypass).
        if (PlayerLocomotionAnim.TryResolve(finalAnimName, out string locoStateName, out PlayerLocomotionFamily family))
        {
            // Sitting is held until WT_STANDING (Relax uses the same sit pose): a later wait/atkwait/walk
            // CrossFade must not stand the pawn up. Sit/stand use PlayExactAnimatorState, not locomotion.
            if (EntityActionVisual.IsSitPoseHeld(objectId))
                return;

            if (snap)
            {
                DesableLastPlayerAnimationElseTrue(objectId, controller);
                SetRecentName(objectId, locoStateName);
                if (PostureClipTiming.IsAnimatorInPostureState(controller.GetAnimator()))
                    AnimPlayback.RestoreAnimatorSpeed(controller);
                if (family == PlayerLocomotionFamily.Walk || family == PlayerLocomotionFamily.Run)
                {
                    LocomotionRates.Refresh(GetModel(objectId).GetActor());
                    ResetMagicCastTriggers(controller);
                }
                else if (family == PlayerLocomotionFamily.AtkWait)
                {
                    AnimPlayback.PrepareGesture(controller);
                }
                else if (family == PlayerLocomotionFamily.Wait)
                {
                    AnimPlayback.RestoreAnimatorSpeed(controller);
                    PlayerLocomotionCycleTiming.TryRefreshIdleCycleRate(controller.GetAnimator(), locoStateName);
                }
                controller.SnapToState(Animator.StringToHash(locoStateName));
                return;
            }

            // Dedicated AtkWait path — breakpoint here to see callers / skip vs play.
            if (family == PlayerLocomotionFamily.AtkWait)
            {
                HandleAtkWaitCrossFade(objectId, controller, locoStateName);
                return;
            }

            if (family == PlayerLocomotionFamily.Walk || family == PlayerLocomotionFamily.Run)
            {
                float releaseFade = LocomotionCrossFadeSettings.ResolveDuration(locoStateName, controller);
                ReleaseBodyToLocomotion(objectId, releaseFade);
            }
            else if (family == PlayerLocomotionFamily.Wait)
            {
                AnimPlayback.RestoreAnimatorSpeed(controller);
                PlayerLocomotionCycleTiming.TryRefreshIdleCycleRate(controller.GetAnimator(), locoStateName);
            }

            if (PlayerLocomotionCrossFade.ShouldSkip(controller, locoStateName, GetCurrentAnimationName(objectId)))
            {
                SetRecentName(objectId, locoStateName);
                // Debug.Log(
                    // $"AnimationManager> skip crossfade {family} player {entity.name} " +
                    // $"state={locoStateName} reason=already_playing");
                return;
            }

            DesableLastPlayerAnimationElseTrue(objectId, controller);
            SetRecentName(objectId, locoStateName);
            // A skill run's scaled animator speed is restored by the run's own exit (#2226 5b S6: SkillAnimationRunner.RestorePawnSpeed),
            // the one owner of run speed; locomotion entry does not reset skill speed. When leaving a posture state
            // (sit / sit_wait / stand) directly for locomotion, restore speed immediately so frame 0 does not run at posture rate.
            if (PostureClipTiming.IsAnimatorInPostureState(controller.GetAnimator()))
                AnimPlayback.RestoreAnimatorSpeed(controller);
            if (family == PlayerLocomotionFamily.Walk || family == PlayerLocomotionFamily.Run)
            {
                LocomotionRates.Refresh(GetModel(objectId).GetActor());
                ResetMagicCastTriggers(controller);
            }
            else if (family == PlayerLocomotionFamily.Wait)
                PlayerLocomotionCycleTiming.TryRefreshIdleCycleRate(controller.GetAnimator(), locoStateName);
            float fadeDuration = LocomotionCrossFadeSettings.ResolveDuration(locoStateName, controller);
            PlayerLocomotionCrossFade.TryPlay(controller, locoStateName, fadeDuration);
            // Debug.Log(
                // $"AnimationManager> start crossfade {family} player {entity.name} " +
                // $"state={locoStateName} duration={fadeDuration:F3}s");
            return;
        }

        DesableLastPlayerAnimationElseTrue(objectId, controller);
        SetRecentName(objectId , finalAnimName);
   
        controller.SetBool(finalAnimName, true, entity.name);
        // Debug.Log($"AnimationManager> start bool name player  {entity.name} animation {finalAnimName}");
    }
}
