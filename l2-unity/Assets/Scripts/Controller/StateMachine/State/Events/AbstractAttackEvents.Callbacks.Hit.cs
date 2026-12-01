using UnityEngine;
using System;

public abstract partial class AbstractAttackEvents
{
    private void CallBackAnimationFinish(string animName)
    {
        foreach (Animation special in _specialsBows)
        {
            if (animName != special.ToString())
            {
                continue;
            }

            if (special.Type == TypesAnimation.MagicAttack && special.Phase != MagicPhase.End)
            {
                return;
            }

            // Melee / SpAtk / Magic return is owned by SMB SwitchToIdle (not Complete).
            // A second WAIT_RETURN CrossFades mid-transition and can freeze the Animator.
            if (special.Type == TypesAnimation.MeleeAttack ||
                special.Type == TypesAnimation.MagicAttack ||
                (!string.IsNullOrEmpty(animName) &&
                 animName.StartsWith("SpAtk", System.StringComparison.Ordinal)))
            {
                return;
            }

            PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.WAIT_RETURN);
            break;
        }
    }

    private void CallBackFinishedHit(string animName)
    {
        PlayerEntity player = _stateMachine != null ? _stateMachine.Player : null;
        if (!IsMeleeAttackShotAnim(animName, player))
        {
            return;
        }

        if (player == null)
            return;

        DomainPacketServices.LocalPlayer.RemoveProceduralPose();
    }
}
