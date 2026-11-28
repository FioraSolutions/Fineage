using UnityEngine;

public partial class MonsterStateDeath : MonsterStateBase
{
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        LoadComponents(animator);
        if (InHoldReentry)
        {
            // Our own Play(HoldNorm) re-entered this state: stay frozen on the last frame. Resetting the speed here
            // let the clip run 0.999 -> past the 0.0078 AnimNotify of the next loop, which re-fired the death
            // sound on every hold (corpse "gremlin_death" 2.7-6.9 s after the death, up to 5 times).
            _holdReentry = false;
            SetSpeed(animator, 0f);
            return;
        }
        StopAnimationTrigger(animator, parameterName);
        // Unstick after a frozen atk (patkspd=0 from missing Zone PAtk).
        if (_networkAnimationController != null)
            _networkAnimationController.SetPAtkSpeed(1f);
        SetSpeed(animator, 1f);
        // Death SFX is owned by EntityActionVisual.PlayDeath → MonsterCombatSound
        // (CrossFade path; SMB alone was easy to miss / double).

        if (IsPoseHeld())
            SetSpeed(animator, 0f);
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (animator == null || animator.IsInTransition(layerIndex))
            return;

        // Play() may not re-enter the state at all: never leave the flag armed for a later real Enter/Exit.
        if (_holdReentry && !InHoldReentry)
            _holdReentry = false;

        if (IsPoseHeld())
        {
            SetSpeed(animator, 0f);
            return;
        }

        // Freeze before the clip can wrap: one frame is < 1% of the clip, so at HoldFrom the next loop's first
        // notifies (AnimNotify at 0.0078) are still out of reach. Looping or not, the pose stays the last frame.
        if (stateInfo.normalizedTime < HoldFrom)
            return;

        if (_entity != null && _entity.ActionSlot != null)
            _entity.ActionSlot.DeathPoseHeld = true;
        if (CombatTrace.Enabled)
            CombatTrace.Write("anim.death-hold", "id=" + (_entity != null && _entity.Identity != null ? _entity.Identity.Id : 0) +
                " norm=" + stateInfo.normalizedTime.ToString("F3"));
        _holdReentry = true;
        _holdFrame = Time.frameCount;
        animator.Play(stateInfo.fullPathHash, layerIndex, HoldNorm);
        SetSpeed(animator, 0f);
    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        // Exit caused by our own hold Play(): keep the held pose and the frozen speed.
        if (InHoldReentry)
            return;
        bool backToDeath = animator != null
            && animator.IsInTransition(layerIndex)
            && animator.GetNextAnimatorStateInfo(layerIndex).IsName(MonsterAnim.Death);
        if (backToDeath)
            return;

        SetSpeed(animator, 1f);
        if (_entity != null && _entity.ActionSlot != null)
            _entity.ActionSlot.DeathPoseHeld = false;
    }
}
