using UnityEngine;

public class PlayerStateWalk : StateMachineBehaviour
{
    static IAnimationManager Animations(Animator animator) => BaseAnimationController.RequireAnimationManager(animator);
    public string parameterName;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        Animations(animator).StopCurrentAnimation(AnimatorUtils.GetObjectId(animator), parameterName);
    }
}
