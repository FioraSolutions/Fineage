using UnityEngine;

public class PlayerStateWait : StateMachineBehaviour
{
    public string parameterName;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        BaseAnimationController.StateMachineStopCurrentAnimation(animator, parameterName);
        PlayerLocomotionCycleTiming.ApplyStationaryCycleRate(animator, parameterName);
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerLocomotionCycleTiming.ApplyStationaryCycleRate(animator, parameterName);
    }

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerLocomotionCycleTiming.RestoreRootAnimatorSpeedAfterStationary(animator);
    }
}
