using UnityEngine;

/// <summary>
/// Occasional one-shot SpWait fidget (Interlude client PlayAnim), then return to wait.
/// Must not restart the clip — that cancelled the wait transition and looped SpWait forever.
/// </summary>
public class NpcStateSpWait : NpcStateBase
{
    bool _exitArmed;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        LoadComponents(animator);
        // Official yawn is AnimNotify_Sound on Social_waiting_* (radius 30). Do not
        // invent a Combat-routed voice here.
        SetBool("spwait", false);
        _exitArmed = true;
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (_entity != null
            && _entity.Identity != null
            && AnimationPacketServices.Moves != null
            && AnimationPacketServices.Moves.IsMoving(_entity.Identity.Id))
        {
            SetBool("wait", true);
            SetBool("spwait", false);
            return;
        }

        if (stateInfo.normalizedTime < 0.92f)
            return;

        // Re-assert until the graph actually leaves SpWait (AnyState blend races).
        SetBool("wait", true);
        SetBool("spwait", false);
        if (!_exitArmed)
            return;

        _exitArmed = false;
        NpcIdleScheduler.Ensure(_entity)?.Reschedule();
    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        SetBool("spwait", false);
    }
}
