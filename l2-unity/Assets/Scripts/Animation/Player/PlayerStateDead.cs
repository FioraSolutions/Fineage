using UnityEngine;

public class PlayerStateDead : PlayerStateBase
{
    static IAnimationManager Animations(Animator animator) => BaseAnimationController.RequireAnimationManager(animator);
    public string parameterName;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        // CrossFade path does not set the death bool; clear leftover AnyState bool if any.
        if (!string.IsNullOrEmpty(parameterName) && animator.GetBool(parameterName))
        {
            Animations(animator).StopCurrentAnimation(
                AnimatorUtils.GetObjectId(animator), parameterName);
        }
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
    }
}
