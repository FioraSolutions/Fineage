using UnityEngine;

public class PlayerStateAtkWait : PlayerStateBase
{
    public string parameterName;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        BaseAnimationController.StateMachineStopCurrentAnimation(animator, parameterName);
    }
}
