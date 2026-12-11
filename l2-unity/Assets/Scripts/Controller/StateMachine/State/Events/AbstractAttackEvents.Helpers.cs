
using UnityEngine;

public abstract partial class AbstractAttackEvents : StateBase
{
    public override void Exit()
    {
        base.Exit();
        // The cast channel is owned by the skill run: it releases its own hold in
        // SkillAnimationRunner.FinishRun on every outcome, and an abort/stun/death goes through
        // MagicSkillPresentation.CancelCastChannel. Releasing by kind here would also fire for a
        // state that is leaving after a newer cast already took the channel.
        CombatPacketServices.Facing?.EndFollow(ResolveFacingObjectId(), "state-exit");
        if (!_isSubscribed) return;
        _isSubscribed = false;

        if (_events != null)
        {
            _events.OnAnimationFinished -= CallBackAnimationFinish;
            _events.OnAnimationStartShoot -= CallBackStartShoot;
            _events.OnAnimationFinishedHit -= CallBackFinishedHit;
        }

        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (executor != null)
            executor.OnAllAnimationFinished -= OnAllAnimationFinishedFromExecutor;
    }

    private int ResolveFacingObjectId()
    {
        if (_stateMachine != null)
        {
            return _stateMachine.GetObjectId();
        }

        if (DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.Identity != null)
        {
            return DomainPacketServices.LocalPlayer.Identity.Id;
        }

        return 0;
    }

    private void OnAllAnimationFinishedFromExecutor(AnimationEventsBase actions, SkillRunEnd end, bool ownsTrack)
    {
        if (actions == null || _events == null || actions != _events)
        {
            return;
        }

        if (_stateMachine != null && _stateMachine.Player != null)
        {
            int objectId = _stateMachine.Player.Identity.Id;
            // Only a run that still owns the track at its end restores the speed; a newer cast keeps its own.
            SkillAnimationRunner.RestorePawnSpeedAfterRun(ControllerPacketServices.Animations, objectId, end, ownsTrack);
        }

        // The cast channel is owned by the skill run and released by the run's own exit
        // (SkillAnimationRunner.FinishRun). Releasing it here by kind would also fire for a run that
        // was preempted, closing the channel the newer cast just opened.
        // Pose return is owned by combat SMB (SpAtk / Magic / jatk SwitchToIdle).
    }
}
