using UnityEngine;

public partial class PlayerStateSpAtk : StateMachineBehaviour
{
    /// <summary>This state enter (generation + ordinal); its finish can complete only the phase this enter is bound to.</summary>
    PhaseToken _phaseToken;

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        int objectId = AnimatorUtils.GetObjectId(animator);
        Animations.SetStatePAtkSpeed(objectId, _linearPatkSpd, false, "PlayerStateSpAtk.Combat.cs");

        float elapsed = Time.time - _startTime;
        if (elapsed >= _serverHitTime && !_hitExecuted)
            _hitExecuted = true;

        if (stateInfo.normalizedTime >= SpAtkSpeedMath.SwitchToIdleNormalizedTime)
            SwitchToIdle(animator);
    }

    private void SwitchToIdle(Animator animator)
    {
        if (_isSwitchIdle)
            return;

        _isSwitchIdle = true;
        int objectId = AnimatorUtils.GetObjectId(animator);
        Animations.SetStatePAtkSpeed(objectId, 1f, true, "PlayerStateSpAtk.Combat.cs");
        AnimPlayback.RestoreAnimatorSpeed(animator);

        string phaseName = Animations != null
            ? Animations.GetCurrentAnimationName(objectId)
            : null;
        if (string.IsNullOrEmpty(phaseName))
            phaseName = motionName;

        Animations?.NotifyMagicPhaseFinished(_phaseToken, phaseName);

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        if (DomainPacketServices.LocalPlayer != null)
            DomainPacketServices.LocalPlayer.IsAttack = false;
        if (PlayerStatePacketServices.PlayerState != null && PlayerStatePacketServices.PlayerState.ShouldKeepLocomotion())
            return;
        PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
        PlayerStatePacketServices.PlayerState.NotifyEvent(Event.WAIT_RETURN, NewIdleState.WaitReturnFromCombatSmb);
    }

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        Animations.SetStatePAtkSpeed(AnimatorUtils.GetObjectId(animator), 1f, true, "PlayerStateSpAtk.Combat.cs");
        AnimPlayback.RestoreAnimatorSpeed(animator);
    }
}
