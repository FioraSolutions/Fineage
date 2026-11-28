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
        _exitViaSwitchToIdle = false;
        _dieTargetLatched = false;
        _lastSwitchDenyReason = "";
        _milestoneMask = 0;
        _lastAnimNormalized = 0f;

        int objectId = animator.GetInteger(AnimatorUtils.OBJECT_ID);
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

        _clipLengthSec = timeAnimation;
        _fullCycleMs = GetFullAttackCycleMs(objectId, parameterName);
        _startTime = Time.time;
        _endTime = TimeUtils.ConvertMsToSec(_fullCycleMs);

        // Linear rate: play whole clip over full server attack cycle (not timeAtk/2).
        // After a chase, current clip is still run_* — do not use that length for patkspd.
        if (_rateFromSwingClip)
        {
            _linearPatkSpd = Animations.ApplyLinearMeleePAtkSpeed(
                objectId, parameterName, timeAnimation);
        }

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        _swingSequence = PlayerSwingSequence.Current;
        StopAnimationTrigger(animator, parameterName);
    }
}
