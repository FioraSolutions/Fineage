using UnityEngine;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    void ApplyFrozenPlayableSpeeds()
    {
        if (!IsGraphAlive || _animator == null || !AbnormalAnimFreezeGate.IsFrozen(_animator))
            return;

        if (_controllerPlayable.IsValid())
            _controllerPlayable.SetSpeed(0f);
        if (_clipPlayable.IsValid())
            _clipPlayable.SetSpeed(0f);
    }

    bool IsAbnormalMotionFrozen() =>
        _animator != null && AbnormalAnimFreezeGate.IsFrozen(_animator);

    float ClampPlayableSpeed(float requestedSpeed)
    {
        if (_animator == null)
            return requestedSpeed;
        return AbnormalAnimFreezeGate.ClampSpeed(_animator, requestedSpeed);
    }

    /// <summary>Re-applies zero speeds on the motion graph after bind or while petrified.</summary>
    public void SyncAbnormalMotionFreeze() => ApplyFrozenPlayableSpeeds();

    public void RestoreSpeedAfterAbnormalFreeze(float controllerSpeed)
    {
        if (!IsGraphAlive)
            return;
        SetControllerSpeed(controllerSpeed);
        if (_active && !_finished && _clipPlayable.IsValid())
            _clipPlayable.SetSpeed(ClampPlayableSpeed(_speed));
    }
}