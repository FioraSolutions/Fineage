using UnityEngine;

public partial class PlayerStateJAtk
{
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        AnimatorClipInfo[] clipInfos = animator.GetNextAnimatorClipInfo(layerIndex);
        if (clipInfos == null || clipInfos.Length == 0)
        {
            clipInfos = animator.GetCurrentAnimatorClipInfo(layerIndex);
        }

        _isSwitchIdle = false;
        _dieTargetLatched = false;
        _milestoneMask = 0;
        _lastAnimNormalized = 0f;

        int objectId = AnimatorUtils.GetObjectId(animator);
        _rateFromSwingClip = false;
        float timeAnimation = 1f;
        if (clipInfos != null && clipInfos.Length > 0 && clipInfos[0].clip != null &&
            PlayerBasicAttackAnim.IsSwingClipName(clipInfos[0].clip.name))
        {
            timeAnimation = clipInfos[0].clip.length;
            _rateFromSwingClip = true;
        }
        else if (PlayerBasicAttackAnim.TryGetSwingClipLength(
            animator, layerIndex, out float swingLen, out _))
        {
            timeAnimation = swingLen;
            _rateFromSwingClip = true;
        }

        _fullCycleMs = GetFullAttackCycleMs(objectId, parameterName);
        _startTime = Time.time;
        _endTime = TimeUtils.ConvertMsToSec(_fullCycleMs);

        // Linear rate: play whole clip over full server attack cycle (not timeAtk/2).
        // After a chase, current clip is still run_* — do not use that length for patkspd.
        if (_rateFromSwingClip)
        {
            _linearPatkSpd = Animations(animator)?.ApplyLinearMeleePAtkSpeed(
                objectId, parameterName, timeAnimation) ?? _linearPatkSpd;
        }

        Entity swingEntity = null;
        World world = WorldApplyPacketServices.GameWorld;
        if (world != null && objectId > 0)
            swingEntity = world.GetEntityNoLockSync(objectId);
        if (swingEntity == null)
            swingEntity = DomainPacketServices.LocalPlayer;
        if (_rateFromSwingClip && swingEntity != null && CombatDiagHooks.IsMeleeEntity(swingEntity))
        {
            string clipName = clipInfos != null && clipInfos.Length > 0 && clipInfos[0].clip != null &&
                PlayerBasicAttackAnim.IsSwingClipName(clipInfos[0].clip.name)
                ? clipInfos[0].clip.name
                : parameterName;
            CombatDiagHooks.OnAnimClip(
                swingEntity,
                clipName,
                timeAnimation,
                _linearPatkSpd > 0.0001f ? _linearPatkSpd : 1f,
                _fullCycleMs);
        }

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        _swingSequence = PlayerSwingSequence.Current;
        StopAnimationTrigger(animator, parameterName);
    }
}
