using UnityEngine;

public partial class PlayerStateJatkBow : StateMachineBehaviour
{
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        _isSwitchIdle = false;
        _swingSequence = PlayerSwingSequence.Current;
        _startTime = Time.time;

        AnimationClip clip = AnimationDataCache.GetOverrideClip(animator, motionName);
        float clipLength = clip != null ? clip.length : AnimationDataCache.GetOverrideLength(animator, motionName);
        if (clipLength <= 0.01f)
            clipLength = Mathf.Max(stateInfo.length, 0.01f);

        int objectId = AnimatorUtils.GetObjectId(animator);
        World world = WorldApplyPacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(objectId) : null;

        // Same linear attack-cycle pipeline as melee / SpAtkBow (500000/pAtkSpd, or sptimeatk).
        if (Animations != null)
            Animations.ApplyLinearMeleePAtkSpeed(objectId, string.IsNullOrEmpty(motionName) ? parameterName : motionName, clipLength);

        float cycleMs = AttackTimingHelper.ResolveAttackCycleMs(
            entity, string.IsNullOrEmpty(motionName) ? parameterName : motionName);
        _endTime = _startTime + TimeUtils.ConvertMsToSec(cycleMs);

        // The arrow is nocked from the paperdoll lhand item at the clip's AnimNotify_AttackPreShot and released at
        // AnimNotify_AttackShot (HitManager.Ranged), for the local player and every other bow user alike.

        if (AnimatorUtils.IsLocalPlayerAnimator(animator))
            StopAnimationTrigger(animator, parameterName);
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (_startTime < 0f)
            return;

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        if (Time.time >= _endTime)
            SwitchToIdle();
    }
}
