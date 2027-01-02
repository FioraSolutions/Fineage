using UnityEngine;

public partial class PlayerStateJAtk : StateMachineBehaviour
{
    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        int objectId = AnimatorUtils.GetObjectId(animator);
        if (!_rateFromSwingClip &&
            PlayerBasicAttackAnim.TryGetSwingClipLength(animator, layerIndex, out float swingLen, out string swingClipName))
        {
            _linearPatkSpd = Animations(animator)?.ApplyLinearMeleePAtkSpeed(
                objectId, parameterName, swingLen) ?? _linearPatkSpd;
            _rateFromSwingClip = true;
            Entity swingEntity = WorldApplyPacketServices.GameWorld != null && objectId > 0
                ? WorldApplyPacketServices.GameWorld.GetEntityNoLockSync(objectId)
                : DomainPacketServices.LocalPlayer;
            if (swingEntity != null && CombatDiagHooks.IsMeleeEntity(swingEntity))
            {
                CombatDiagHooks.OnAnimClip(
                    swingEntity,
                    !string.IsNullOrEmpty(swingClipName) ? swingClipName : parameterName,
                    swingLen,
                    _linearPatkSpd > 0.0001f ? _linearPatkSpd : 1f,
                    _fullCycleMs);
            }
        }
        if (_startTime >= 0f && _rateFromSwingClip)
            Animations(animator)?.SetStatePAtkSpeed(objectId, _linearPatkSpd, "PlayerStateJAtk.Lifecycle.Core.cs");

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        float timeOut = Time.time - _startTime;
        _lastAnimNormalized = stateInfo.normalizedTime % 1f;
        LogAnimMilestones(timeOut);
        LogDieTargetLatch(timeOut);

        if (timeOut >= _endTime)
        {
            SwitchToIdle(stateInfo);
        }
    }

    private void LogDieTargetLatch(float elapsedSec)
    {
        if (_dieTargetLatched)
        {
            return;
        }

        if (!IsDieTarget())
        {
            return;
        }

        _dieTargetLatched = true;
        float elapsedMs = TimeUtils.ConvertSecToMs(elapsedSec);
        bool isAttack = DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.IsAttack;
        // Debug.Log(
            // $"{JATK_EARLY_LOG} DIE_TARGET_LATCH anim={parameterName} " +
            // $"wallElapsedMs={elapsedMs:F1}/{_fullCycleMs:F1} animNorm={_lastAnimNormalized:F3} " +
            // $"isAttack={isAttack} " +
            // $"note=SwitchToIdle_still_waits_for_wall_cycle_unless_external_CrossFade");
    }
}
