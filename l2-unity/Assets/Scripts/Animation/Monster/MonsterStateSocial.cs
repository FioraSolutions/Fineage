using UnityEngine;

/// <summary>
/// Monster_Basic <c>social01</c> has no graph exit: when the random-idle social clip ends, return to wait
/// through the shared animation manager (same hand-off as <see cref="BaseAnimationController.PlayGesture"/> on players).
/// </summary>
public class MonsterStateSocial : StateMachineBehaviour
{
    const float FinishNorm = 0.95f;
    bool _switched;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        _switched = false;
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (_switched || stateInfo.normalizedTime < FinishNorm || animator.IsInTransition(layerIndex))
            return;
        ReturnToWait(animator);
    }

    void ReturnToWait(Animator animator)
    {
        _switched = true;
        int objectId = AnimatorUtils.GetObjectId(animator);
        if (!BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager animations))
            return;
        if (animations == null || objectId == 0)
            return;

        AnimationPacketServices.QueueOnMain(() =>
            animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true));
    }
}