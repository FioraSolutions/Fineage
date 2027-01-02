using System;
using UnityEngine;

public partial class BaseAnimationController
{
    const float GestureFinishNorm = 0.95f;

    string _activeGestureStateName;
    bool _gestureStandRequested;
    bool _gestureReachedState;
    float _gestureStandRequestedTime;
    float _gestureStartTime;

    /// <summary>Starts a one-shot gesture (pickup, social01, …) and tracks return to wait on the controller.</summary>
    public void PlayGesture(string stateName)
    {
        if (string.IsNullOrEmpty(stateName) || !TryGetAnimator())
            return;

        _activeGestureStateName = stateName;
        _gestureStandRequested = false;
        _gestureReachedState = false;
        _gestureStandRequestedTime = 0f;
        _gestureStartTime = Time.time;

        CrossFadeInFixedTime(stateName, LocomotionCrossFadeSettings.FixedDuration);
    }

    void StepGestureReturn()
    {
        if (string.IsNullOrEmpty(_activeGestureStateName) || !TryGetAnimator())
            return;

        VisibleLayerState visible = GetVisibleState(0);
        string gesture = _activeGestureStateName;

        if (visible.InTransition && visible.Next.IsName(gesture))
            return;

        if (visible.IsCurrentNamed(gesture))
        {
            _gestureReachedState = true;
            if (visible.InTransition)
                return;
            if (visible.Current.normalizedTime < GestureFinishNorm)
                return;
            if (!_gestureStandRequested)
                RequestStandAfterGesture();
            return;
        }

        if (_gestureReachedState)
        {
            ClearGestureTracking();
            return;
        }

        if (!_gestureReachedState && !_gestureStandRequested && Time.time - _gestureStartTime > 0.5f)
        {
            Debug.LogError(
                "[MotionPipeline] Gesture '" + gesture + "' on '" + name
                + "' never entered the gesture state within 0.5s.");
            ClearGestureTracking();
            return;
        }

        if (_gestureStandRequested && Time.time - _gestureStandRequestedTime > 0.5f)
        {
            Debug.LogError(
                "[MotionPipeline] Gesture '" + gesture + "' on '" + name
                + "' still active 0.5s after stand was requested.");
            ClearGestureTracking();
        }
    }

    void RequestStandAfterGesture()
    {
        _gestureStandRequested = true;
        _gestureStandRequestedTime = Time.time;

        int objectId = ObjectId;
        if (_animationManager == null || objectId == 0)
        {
            Debug.LogError(
                "[MotionPipeline] RequestStandAfterGesture on '" + name + "': cannot play wait — "
                + (_animationManager == null ? "no IAnimationManager" : "ObjectId==0") + ".");
            return;
        }

        IAnimationManager animations = _animationManager;

        if (EntityActionVisual.IsSitPoseHeld(objectId))
        {
            ClearGestureTracking();
            return;
        }

        bool local = AnimatorUtils.IsLocalPlayerAnimator(_animator);
        bool autoAttack = local
            && DomainPacketServices.LocalPlayer != null
            && DomainPacketServices.LocalPlayer.isAutoAttack;

        bool isPickup = string.Equals(_activeGestureStateName, "pickup", StringComparison.OrdinalIgnoreCase);
        if (local && isPickup && PlayerStatePacketServices.PlayerState != null)
        {
            PlayerState st = PlayerStatePacketServices.PlayerState.State;
            if (st == PlayerState.MAGIC_SKILLS || st == PlayerState.PHYSICAL_SKILLS)
                PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
        }

        if (local && autoAttack && PlayerStatePacketServices.PlayerState != null)
        {
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.WAIT_RETURN);
            ClearGestureTracking();
            return;
        }

        animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true);
    }

    void ClearGestureTracking()
    {
        if (string.Equals(
                _activeGestureStateName,
                InterludeSocialAnimationCatalog.SocialAnimatorStateName,
                StringComparison.OrdinalIgnoreCase))
        {
            Entity entity = GetComponentInParent<Entity>();
            SocialActionWeaponPresentation.Clear(entity);
        }

        _activeGestureStateName = null;
        _gestureStandRequested = false;
        _gestureReachedState = false;
    }

    /// <summary>True while <see cref="PlayGesture"/> is driving <paramref name="gestureStateName"/>.</summary>
    public bool IsGestureActive(string gestureStateName)
    {
        if (string.IsNullOrEmpty(gestureStateName) || string.IsNullOrEmpty(_activeGestureStateName))
            return false;
        return string.Equals(_activeGestureStateName, gestureStateName, StringComparison.OrdinalIgnoreCase);
    }
}