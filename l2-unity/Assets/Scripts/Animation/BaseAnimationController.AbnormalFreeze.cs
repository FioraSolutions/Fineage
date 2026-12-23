using UnityEngine;

public partial class BaseAnimationController
{
    /// <summary>
    /// Interlude petrify / freeze / paralyze: pause root animator and the cast <see cref="PlayableGraph"/> output.
    /// </summary>
    public void ApplyAbnormalMotionFreeze()
    {
        if (!TryGetAnimator())
            return;

        AbnormalAnimFreezeGate.SetFrozen(_animator, true);
        AnimPlayback.SetAnimatorSpeed(_animator, 0f);
        EnsureCastPlayable();
        _castPlayable?.SyncAbnormalMotionFreeze();
    }

    /// <summary>Restores playback through the canonical animator-speed path (not a stale pre-freeze speed).</summary>
    public void ClearAbnormalMotionFreeze()
    {
        if (!TryGetAnimator())
            return;

        AbnormalAnimFreezeGate.ClearAnimator(_animator);
        AnimPlayback.RestoreAnimatorSpeed(this);
        if (_castPlayable != null && _castPlayable.IsGraphAlive)
            _castPlayable.RestoreSpeedAfterAbnormalFreeze(_animator.speed);
    }
}