using UnityEngine;

public partial class PlayerStateJatkBow : StateMachineBehaviour
{
    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (Animations != null)
            Animations.SetStatePAtkSpeed(AnimatorUtils.GetObjectId(animator), 1f, "PlayerStateJatkBow.Helpers.cs");
    }

    private void SwitchToIdle()
    {
        if (_isSwitchIdle)
            return;

        // A newer swing was ordered meanwhile: its state owns the return to idle (see PlayerSwingSequence).
        if (PlayerSwingSequence.IsSuperseded(_swingSequence))
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("anim.idle-skip", "who=local anim=" + parameterName + " reason=newer-swing");
            return;
        }
        _isSwitchIdle = true;
        // ReplayAttackTrace.Write(
            // "BOW_SWITCH_IDLE",
            // DomainPacketServices.LocalPlayer,
            // DomainPacketServices.LocalPlayer != null ? DomainPacketServices.LocalPlayer.GetTargetEntity() : null,
            // "elapsed=" + (Time.time - _startTime).ToString("F3") +
            // " endAt=" + _endTime.ToString("F3") +
            // " releaseAt=" + _releaseAt.ToString("F3"));
        if (DomainPacketServices.LocalPlayer != null)
            DomainPacketServices.LocalPlayer.IsAttack = false;
        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        PlayerController mover = ControllerPacketServices.Player;
        if (machine != null && mover != null && machine.TryFlushPendingMoveToPawn(mover))
            return;
        if (machine != null && machine.ShouldKeepLocomotion())
            return;
        if (machine == null)
            return;
        machine.ChangeIntention(Intention.INTENTION_IDLE);
        machine.NotifyEvent(Event.WAIT_RETURN, NewIdleState.WaitReturnFromCombatSmb);
    }

    private void StopAnimationTrigger(Animator animator, string animParameterName)
    {
        // CrossFade combat path: jatk*_bow is a state name, not a Bool param.
        if (!AnimatorBoolSet.HasBool(animator, animParameterName))
            return;
        if (animator.GetBool(animParameterName))
        {
            Animations.StopCurrentAnimation(
                AnimatorUtils.GetObjectId(animator), animParameterName, "player");
        }
    }
}
