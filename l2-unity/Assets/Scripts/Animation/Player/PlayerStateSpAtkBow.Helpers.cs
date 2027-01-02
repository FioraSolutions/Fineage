using UnityEngine;

public partial class PlayerStateSpAtkBow : StateMachineBehaviour
{
    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        Animations(animator)?.SetStatePAtkSpeed(AnimatorUtils.GetObjectId(animator), 1f, "PlayerStateSpAtkBow.Helpers.cs");
    }

    private void SwitchToIdle(Animator animator)
    {
        if (_isSwitchIdle)
            return;

        _isSwitchIdle = true;
        if (DomainPacketServices.LocalPlayer != null)
            DomainPacketServices.LocalPlayer.IsAttack = false;

        int objectId = AnimatorUtils.GetObjectId(animator);
        string phaseName = true
            ? Animations(animator)?.GetCurrentAnimationName(objectId)
            : null;
        if (string.IsNullOrEmpty(phaseName))
            phaseName = !string.IsNullOrEmpty(parameterName) ? parameterName : motionName;

        Animations(animator)?.NotifyMagicPhaseFinished(_phaseToken, phaseName);

        if (PlayerStatePacketServices.PlayerState != null && PlayerStatePacketServices.PlayerState.ShouldKeepLocomotion())
            return;
        PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
        PlayerStatePacketServices.PlayerState.NotifyEvent(Event.WAIT_RETURN, NewIdleState.WaitReturnFromCombatSmb);
    }
}
