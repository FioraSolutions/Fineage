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

        // [agent 1] Only a dead entity holds a corpse pose. A pooled monster comes back from the pool still in this
        // state (stale Animator); it "held" a LIVING respawned gremlin 16 ms after EntitySpawn, and the real death then
        // found DeathPoseHeld already set and skipped its clip (playtest 19:18-19:24: death animation "sometimes" missing).
        if (_entity != null && !_entity.GetDead())
        {
            if (_loggedStale)
                return;
            _loggedStale = true;
            if (CombatTrace.Enabled)
                CombatTrace.Write("anim.death-stale", "id=" + (_entity.Identity != null ? _entity.Identity.Id : 0));
            FineageLog.Error(
                FineageLogCategory.World,
                "MonsterStateDeath: Death state running on a living entity id="
                + (_entity.Identity != null ? _entity.Identity.Id : 0) + " (stale pooled Animator); hold refused.");
            return;
        }

        if (_entity != null && _entity.ActionSlot != null)
            _entity.ActionSlot.DeathPoseHeld = true;
        // [agent 1] One trace line at hold start, not every frame the pose is re-held (playtest 19:18-19:24
        // spammed anim.death-hold while the corpse sat).
        if (CombatTrace.Enabled && !_holdTraced)
        {
            _holdTraced = true;
            CombatTrace.Write("anim.death-hold", "id=" + (_entity != null && _entity.Identity != null ? _entity.Identity.Id : 0) +
                " norm=" + stateInfo.normalizedTime.ToString("F3"));
        }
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
        _loggedStale = false;
        _holdTraced = false;
        if (_entity != null && _entity.ActionSlot != null)
            _entity.ActionSlot.DeathPoseHeld = false;
    }
}
