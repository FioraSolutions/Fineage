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

        BaseAnimationController motion = ResolveMotionController();
        if (motion != null)
        {
            _motionController = motion;
            motion.ApplyAbnormalMotionFreeze();
        }
        else
        {
            Animator animator = ResolveFreezeAnimator();
            if (animator != null)
            {
                _frozenAnimator = animator;
                AbnormalAnimFreezeGate.SetFrozen(animator, true);
                AnimPlayback.SetAnimatorSpeed(animator, 0f);
            }
        }

        _animFrozen = true;
    }

    void EnforceAnimFreeze()
    {
        if (!PoseFreezesAnimator(_pose))
            return;

        BaseAnimationController motion = _motionController ?? ResolveMotionController();
        if (motion != null)
        {
            _motionController = motion;
            motion.ApplyAbnormalMotionFreeze();
        }
        else
        {
            Animator animator = ResolveFreezeAnimator();
            if (animator == null)
                return;
            _frozenAnimator = animator;
            AbnormalAnimFreezeGate.SetFrozen(animator, true);
            if (animator.speed > 0.0001f)
                AnimPlayback.SetAnimatorSpeed(animator, 0f);
        }

        _animFrozen = true;
    }

    BaseAnimationController ResolveMotionController()
    {
        if (_entity == null)
            _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
        if (_entity != null)
        {
            BaseAnimationController onEntity = _entity.GetComponent<BaseAnimationController>();
            if (onEntity != null)
                return onEntity;
        }

        return GetComponent<BaseAnimationController>() ?? GetComponentInChildren<BaseAnimationController>(true);
    }

    Animator ResolveFreezeAnimator() => GetComponentInChildren<Animator>(true);

    void ClearAnimFreeze()
    {
        if (_motionController != null)
        {
            _motionController.ClearAbnormalMotionFreeze();
            _motionController = null;
        }
        else if (_frozenAnimator != null)
        {
            AbnormalAnimFreezeGate.ClearAnimator(_frozenAnimator);
            AnimPlayback.RestoreAnimatorSpeed(_frozenAnimator);
        }

        _frozenAnimator = null;
        _speedBeforeFreeze = 1f;
        _animFrozen = false;
    }
}