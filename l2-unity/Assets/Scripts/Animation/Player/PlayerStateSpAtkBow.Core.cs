using UnityEngine;

public partial class PlayerStateSpAtkBow : StateMachineBehaviour
{
    /// <summary>This state enter (generation + ordinal); its finish can complete only the phase this enter is bound to.</summary>
    PhaseToken _phaseToken;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (Animations != null)
        {
            // The same name the finish reports (SwitchToIdle).
            int enterId = AnimatorUtils.GetObjectId(animator);
            string entered = Animations.GetCurrentAnimationName(enterId);
            if (string.IsNullOrEmpty(entered))
                entered = !string.IsNullOrEmpty(parameterName) ? parameterName : motionName;
            _phaseToken = Animations.RecordStateEnter(enterId, entered);
        }
        else
        {
            _phaseToken = default;
        }
        _isSwitchIdle = false;
        _startTime = Time.time;

        float clipLength = AnimationDataCache.GetOverrideLength(animator, motionName);
        if (clipLength <= 0.01f)
            clipLength = Mathf.Max(stateInfo.length, 0.01f);

        int objectId = AnimatorUtils.GetObjectId(animator);
        int serverTimeMs = animator.GetInteger("sptimeatk");
        World world = WorldApplyPacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(objectId) : null;
        float cycleMs = serverTimeMs > 0
            ? serverTimeMs
            : AttackTimingHelper.ResolveAttackCycleMs(entity, parameterName);
        _endTime = Mathf.Max(0.01f, cycleMs / 1000f);
        _linearSpeed = AttackTimingHelper.ComputeLinearPAtkSpeed(clipLength, cycleMs);
        Animations.SetStatePAtkSpeed(objectId, _linearSpeed, false, "PlayerStateSpAtkBow.Core.cs");
        // Debug.Log(
            // $"[PATKSPD] SpAtkBow objectId={objectId} anim={parameterName} " +
            // $"sptimeatk={serverTimeMs} cycleMs={cycleMs:F1} clipSec={clipLength:F3} patkspd={_linearSpeed:F3}");
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        int objectId = AnimatorUtils.GetObjectId(animator);
        Animations.SetStatePAtkSpeed(objectId, _linearSpeed, false, "PlayerStateSpAtkBow.Core.cs");

        if (!AnimatorUtils.IsLocalPlayerAnimator(animator))
            return;

        float timeOut = Time.time - _startTime;
        if (timeOut >= _endTime)
            SwitchToIdle(animator);
    }
}
