using UnityEngine;

public class PlayerStateRebird : PlayerStateBase
{
    static IAnimationManager Animations(Animator animator) =>
        BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager manager)
            ? manager
            : null;
    public string parameterName;

    // Player_Basic <c>rebirth</c> has no graph exit (every player state is CrossFade-driven), so without this hand-off
    // the Animator stayed in the rebirth state after "to village": last frame held, no idle, and (before the one-shot
    // notify rule) the warm-up sound looping. Same hand-off as PlayerStateSocial / PlayerStatePickup.
    const float FinishNorm = 0.95f;
    bool _switched;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        _switched = false;
        // CrossFade path does not set the rebirth bool; clear leftover AnyState bool if any.
        if (!string.IsNullOrEmpty(parameterName) && animator.GetBool(parameterName))
        {
            Animations(animator)?.StopCurrentAnimation(
                AnimatorUtils.GetObjectId(animator), parameterName);
        }
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (_switched || stateInfo.normalizedTime < FinishNorm || animator.IsInTransition(layerIndex))
            return;

        _switched = true;
        int objectId = AnimatorUtils.GetObjectId(animator);
        if (!BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager animations))
            return;
        if (animations == null || objectId == 0)
            return;

        AnimationPacketServices.QueueOnMain(() =>
        {
            animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true);
        });
    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
    }
}
