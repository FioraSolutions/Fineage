using UnityEngine;

/// <summary>
/// Player_Basic <c>stand</c> has no graph exit: when the stand-up clip ends, hand the posture back to
/// <see cref="EntityActionMachine.CompletePostureTransition"/> with the generation captured on enter, so a stale
/// stand (superseded by a newer sit, a move, or death) never forces the wait pose. Same for hero and remotes.
/// </summary>
public class PlayerStateStand : PlayerStateBase
{
    const float FinishNorm = 0.95f;
    bool _switched;
    int _generation;

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        _switched = false;
        int objectId = AnimatorUtils.GetObjectId(animator);
        _generation = objectId != 0 ? PostureTracker.GenerationOf(objectId) : 0;
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (_switched || stateInfo.normalizedTime < FinishNorm || animator.IsInTransition(layerIndex))
            return;

        _switched = true;
        Entity entity = animator.GetComponentInParent<Entity>();
        if (entity == null)
        {
            Debug.LogError("[Posture] stand clip ended on animator " + animator.name + " with no Entity parent");
            return;
        }

        int generation = _generation;
        AnimationPacketServices.QueueOnMain(() =>
        {
            EntityActionMachine actions = EntityActionPacketServices.Actions;
            if (actions != null)
                actions.CompletePostureTransition(entity, generation);
        });
    }
}
