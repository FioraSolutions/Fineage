using UnityEngine;

public partial class PlayerStateJAtk : StateMachineBehaviour
{
    private void SwitchToIdle(AnimatorStateInfo stateInfo)
    {
        // Only called after wall-clock attack cycle ends. Do not also require anim norm —
        // pole/slow clips can still be <0.9 when server cycle is done; that skipped WAIT_RETURN.
        //
        // Always leave the swing when the server cycle is done. Guarding on !IsAttack created a
        // deadlock: NewAttackIntention sets IsAttack, and only this method cleared it — so the
        // pawn froze in jatk until a second click (#522). The next AttackDto starts the next swing.
        if (_isSwitchIdle)
            return;

        // The server already ordered the next swing (it can land a few ms before this state's wall-clock end):
        // idling now would cancel the swing that just started. The new state owns the return to idle.
        if (PlayerSwingSequence.IsSuperseded(_swingSequence))
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("anim.idle-skip", "who=local anim=" + parameterName + " reason=newer-swing");
            return;
        }

        float elapsedMs = TimeUtils.ConvertSecToMs(Time.time - _startTime);
        if (DomainPacketServices.LocalPlayer != null)
        {
            CombatDiagHooks.OnAnimEnd(
                DomainPacketServices.LocalPlayer,
                parameterName,
                elapsedMs,
                _fullCycleMs,
                _lastAnimNormalized,
                IsDieTarget() ? "dieTarget" : "cycle-end");
        }
        // Debug.Log(
            // $"{JATK_EARLY_LOG} SwitchToIdle FIRE anim={parameterName} " +
            // $"reason={(IsDieTarget() ? "dieTarget" : "cycle-end")} " +
            // $"wallElapsedMs={elapsedMs:F1}/{_fullCycleMs:F1} animNorm={_lastAnimNormalized:F3} " +
            // $"clipLenSec={_clipLengthSec:F3}");

        if (DomainPacketServices.LocalPlayer != null)
        {
            DomainPacketServices.LocalPlayer.IsAttack = false;
        }

        _isSwitchIdle = true;

        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        PlayerController mover = ControllerPacketServices.Player;
        if (machine != null && mover != null && machine.TryFlushPendingMoveToPawn(mover))
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("chase.flush", "who=local reason=swing-end pending-move-to-pawn");
            return;
        }

        // A Move packet may already have started the walk. Do not pull that back into atkwait.
        if (machine != null && machine.ShouldKeepLocomotion())
        {
            // Debug.Log(
                // $"{JATK_EARLY_LOG} SwitchToIdle SKIP_LOCOMOTION anim={parameterName} " +
                // $"state={PlayerStatePacketServices.PlayerState.State} wallElapsedMs={elapsedMs:F1}/{_fullCycleMs:F1}");
            return;
        }

        if (machine == null)
            return;
        machine.ChangeIntention(Intention.INTENTION_IDLE);
        machine.NotifyEvent(Event.WAIT_RETURN, NewIdleState.WaitReturnFromCombatSmb);
    }
}
