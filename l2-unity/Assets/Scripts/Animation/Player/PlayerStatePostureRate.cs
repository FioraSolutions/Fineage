using UnityEngine;

/// <summary>
/// #2423: attached to Player_Basic <c>sit</c>, <c>sit_wait</c> and <c>stand</c>. Keeps Animator.speed at the
/// retail rate of the clip bound to this state for hero and remote players, including the automatic
/// sit → sit_wait transition. See <see cref="PostureClipTiming"/>.
/// </summary>
public class PlayerStatePostureRate : StateMachineBehaviour
{
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PostureClipTiming.ApplyForState(animator, stateInfo, layerIndex);
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PostureClipTiming.ApplyForState(animator, stateInfo, layerIndex);
    }

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PostureClipTiming.RestoreIfLeavingPosture(animator, layerIndex);
    }
}
