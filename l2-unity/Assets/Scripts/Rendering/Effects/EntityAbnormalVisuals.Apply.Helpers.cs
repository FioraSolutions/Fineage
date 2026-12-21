using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    void ApplyPose(AbnormalPoseKind pose)
    {
        ClearAnimFreeze();

        switch (pose)
        {
            case AbnormalPoseKind.Idle:
                // PlayStandWait → atkwait in combat so NPC weapons stay in the combat idle pose.
                var actions = EntityActionPacketServices.Actions;
                if (actions != null)
                    actions.Set(_entity, EntityActionKind.Idle, null);
                break;
            case AbnormalPoseKind.Petrify:
            case AbnormalPoseKind.Freeze:
            case AbnormalPoseKind.Paralyze:
                ApplyAnimFreeze();
                break;
            case AbnormalPoseKind.None:
            default:
                break;
        }
    }

    void ApplyAnimFreeze()
    {
        if (_animFrozen)
            return;

        if (_entity != null)
            EntityActionVisual.CancelMove(_entity);

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            _frozenAnimator = animator;
            _speedBeforeFreeze = animator.speed > 0.0001f ? animator.speed : 1f;
            // Interlude FLESH_STONE / FREEZING / PARALYZE: freeze skeleton on the current frame.
            AnimPlayback.SetAnimatorSpeed(animator, 0f);
        }

        _animFrozen = true;
    }

    void ClearAnimFreeze()
    {
        if (!_animFrozen)
            return;
        if (_frozenAnimator != null)
            AnimPlayback.SetAnimatorSpeed(_frozenAnimator, _speedBeforeFreeze > 0.0001f ? _speedBeforeFreeze : 1f);
        _frozenAnimator = null;
        _speedBeforeFreeze = 1f;
        _animFrozen = false;
    }
}
