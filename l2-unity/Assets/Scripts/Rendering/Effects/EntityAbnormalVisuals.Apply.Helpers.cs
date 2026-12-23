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

    static bool PoseFreezesAnimator(AbnormalPoseKind pose) =>
        pose == AbnormalPoseKind.Petrify
        || pose == AbnormalPoseKind.Freeze
        || pose == AbnormalPoseKind.Paralyze;

    void ApplyAnimFreeze()
    {
        if (_entity != null)
            EntityActionVisual.CancelMove(_entity);

        Animator animator = ResolveFreezeAnimator();
        if (animator != null)
        {
            if (_frozenAnimator != null && _frozenAnimator != animator)
                AbnormalAnimFreezeGate.ClearAnimator(_frozenAnimator);

            _frozenAnimator = animator;
            if (!_animFrozen)
                _speedBeforeFreeze = animator.speed > 0.0001f ? animator.speed : 1f;
            // Interlude FLESH_STONE / FREEZING / PARALYZE: freeze skeleton on the current frame.
            AbnormalAnimFreezeGate.SetFrozen(animator, true);
            AnimPlayback.SetAnimatorSpeed(animator, 0f);
        }

        _animFrozen = true;
    }

    void EnforceAnimFreeze()
    {
        if (!PoseFreezesAnimator(_pose))
            return;

        Animator animator = ResolveFreezeAnimator();
        if (animator == null)
            return;

        if (_frozenAnimator != animator)
        {
            if (_frozenAnimator != null)
                AbnormalAnimFreezeGate.ClearAnimator(_frozenAnimator);
            _frozenAnimator = animator;
            if (!_animFrozen)
                _speedBeforeFreeze = animator.speed > 0.0001f ? animator.speed : 1f;
        }

        _animFrozen = true;
        AbnormalAnimFreezeGate.SetFrozen(animator, true);
        if (animator.speed > 0.0001f)
            AnimPlayback.SetAnimatorSpeed(animator, 0f);
    }

    Animator ResolveFreezeAnimator() => GetComponentInChildren<Animator>(true);

    void ClearAnimFreeze()
    {
        if (_frozenAnimator != null)
        {
            AbnormalAnimFreezeGate.ClearAnimator(_frozenAnimator);
            AnimPlayback.SetAnimatorSpeed(_frozenAnimator, _speedBeforeFreeze > 0.0001f ? _speedBeforeFreeze : 1f);
        }
        _frozenAnimator = null;
        _speedBeforeFreeze = 1f;
        _animFrozen = false;
    }
}
