using System;
using System.Collections.Generic;
using UnityEngine;

public partial class BaseAnimationController
{
    void DriveTrigger(string paramName)
    {
        // drop_* / race-specific gestures may be missing on the active controller.
        if (!AnimatorBoolSet.HasTrigger(_animator, paramName))
            return;
        _animator.SetTrigger(paramName);
        _castPlayable?.SetTrigger(paramName);
    }

    void DriveResetTrigger(string paramName)
    {
        if (!AnimatorBoolSet.HasTrigger(_animator, paramName))
            return;
        _animator.ResetTrigger(paramName);
        _castPlayable?.ResetTrigger(paramName);
    }

    void DriveCrossFade(string stateName, float duration, int layer)
    {
        RecordStateRequest(Animator.StringToHash(stateName), duration, 0f, normalizedDuration: true, layer);
        _animator.CrossFade(stateName, duration, layer);
        _castPlayable?.CrossFade(Animator.StringToHash(stateName), duration, layer);
    }

    void DriveCrossFadeInFixedTime(string stateName, int stateHash, float fixedDuration, int layer, float fixedTimeOffset)
    {
        if (_animator == null || !_animator.HasState(layer, stateHash))
            return;
        RecordStateRequest(stateHash, fixedDuration, fixedTimeOffset, normalizedDuration: false, layer);
        _animator.CrossFadeInFixedTime(stateName, fixedDuration, layer, fixedTimeOffset);
        _castPlayable?.CrossFadeInFixedTime(stateHash, fixedDuration, layer, fixedTimeOffset);
    }

    public void SetBool(string name, bool value , string entityName = "")
    {
        if (!TryGetAnimator())
            return;

        if (value)
        {
            _lastAnimationVariableName = name;
        }

        DriveBool(name, value);
    }

    public void SetBoolDisabledOther(string nameAnim  , bool value, string[] disableds)
    {
        if (!TryGetAnimator())
            return;
        DisabledOtherAnim(disableds);
        DriveBool(nameAnim, value);
    }

    private void DisabledOtherAnim(string[] disableds)
    {
        if (!TryGetAnimator())
            return;
        foreach (string name in disableds)
        {
            DriveBool(name, false);
        }
    }

    public bool GetBool(string name)
    {
        if (!TryGetAnimator())
            return false;
        // Races without that weapon set (MMagic has no wait_1HS) spammed "Parameter does not exist".
        if (!AnimatorBoolSet.HasBool(_animator, name))
            return false;
        return _animator.GetBool(name);
    }

    public bool IsFinishAnimation(string name)
    {
        if (!TryGetAnimator())
            return false;

        AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);
        bool isName = stateInfo.IsName(name);

        if (GetNormalizedTimeOffsetSpeed() >= 1 && stateInfo.IsName(name))
        {
            return true;

        }

        return false;
    }

    public AnimatorStateInfo GetStateInfo()
    {
        if (!TryGetAnimator())
            return default;
        return  _animator.GetCurrentAnimatorStateInfo(0);
    }

    // Base-layer state request issued this frame. The Animator only starts it on its next evaluation, so a cast graph
    // (re)bound later in the same frame (CastClipPlayable.Bind -> Animator.Rebind) would drop it: the death CrossFade
    // sent with the cast teardown left the corpse standing in wait. Bind re-issues it after restoring the layer.
    int _stateRequestFrame = -1;
    int _stateRequestHash;
    float _stateRequestDuration;
    float _stateRequestOffset;
    bool _stateRequestNormalized;

    void RecordStateRequest(int stateHash, float duration, float fixedTimeOffset, bool normalizedDuration, int layer)
    {
        if (layer != 0)
            return;
        _stateRequestFrame = Time.frameCount;
        _stateRequestHash = stateHash;
        _stateRequestDuration = duration;
        _stateRequestOffset = fixedTimeOffset;
        _stateRequestNormalized = normalizedDuration;
    }

    /// <summary>Re-issues this frame's base-layer state request on <paramref name="animator"/>; false when there is none.</summary>
    internal bool ReissueStateRequestOfThisFrame(Animator animator)
    {
        if (animator == null || _stateRequestFrame != Time.frameCount)
            return false;
        if (_stateRequestNormalized)
            animator.CrossFade(_stateRequestHash, _stateRequestDuration, 0);
        else
            animator.CrossFadeInFixedTime(_stateRequestHash, _stateRequestDuration, 0, _stateRequestOffset);
        return true;
    }

    internal void TryGetStateRequestOfThisFrame(
        out bool hasRequest,
        out int stateHash,
        out float duration,
        out float fixedOffset,
        out bool normalizedDuration)
    {
        hasRequest = _stateRequestFrame == Time.frameCount;
        stateHash = _stateRequestHash;
        duration = _stateRequestDuration;
        fixedOffset = _stateRequestOffset;
        normalizedDuration = _stateRequestNormalized;
    }
}
