using UnityEngine;

public class NpcStateWait : NpcStateBase
{
    public int playSpWaitChancePercent = 3;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        LoadComponents(animator);
        SetBool("spwait", false);
        SetBool("wait", false);
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        RestartNonLoopingClip(animator, stateInfo, layerIndex);

        if (_entity != null
            && _entity.Identity != null
            && AnimationPacketServices.Moves != null
            && AnimationPacketServices.Moves.IsMoving(_entity.Identity.Id))
        {
            SetBool("spwait", false);
            return;
        }

        NpcIdleScheduler sched = NpcIdleScheduler.Ensure(_entity);
        if (sched != null && sched.TryTriggerSpecialIdle())
        {
            if (AnimatorBoolSet.HasBool(animator, "spwait"))
            {
                SetBool("spwait", true);
                sched.OnSpecialIdleTriggered();
                return;
            }
        }

        if (sched == null
            && playSpWaitChancePercent > 0
            && stateInfo.normalizedTime >= 0.92f
            && RandomUtils.ShouldEventHappen(playSpWaitChancePercent))
        {
            SetBool("spwait", true);
        }

        // [agent 1] Official idle / yawn / admiration waves are AnimNotify_Sound on wait
        // and Social_* clips (anim-sequence-notifies.tsv, radius 30 or 50). A 5% roll every
        // Update went through Combat with a default radius and was heard across the village.
    }

    static void RestartNonLoopingClip(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (stateInfo.loop)
            return;

        float cycle = stateInfo.normalizedTime % 1f;
        if (cycle < 0.98f && stateInfo.normalizedTime < 0.98f)
            return;

        animator.Play(stateInfo.fullPathHash, layerIndex, 0f);
    }
}