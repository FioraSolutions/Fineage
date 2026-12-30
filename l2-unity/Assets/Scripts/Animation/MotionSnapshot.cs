using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Captures layer-0 motion and non-trigger parameters from an <see cref="Animator"/> before
/// <see cref="MotionGraphAvatar.Ensure"/> / <c>Rebind</c>, then reapplies to the Animator and to the
/// motion graph's <see cref="AnimatorControllerPlayable"/> without re-reading the Animator for graph sync.
/// </summary>
public readonly struct MotionSnapshot
{
    readonly bool _valid;
    readonly AnimatorNonTriggerParameters.Snapshot _parameters;
    readonly int _objectId;
    readonly AnimatorStateInfo _layer0;
    readonly LayerTransition _transition;
    readonly float _animatorSpeed;
    readonly bool _hasStateRequest;
    readonly int _stateRequestHash;
    readonly float _stateRequestDuration;
    readonly float _stateRequestOffset;
    readonly bool _stateRequestNormalized;

    public bool IsValid => _valid;

    MotionSnapshot(
        AnimatorNonTriggerParameters.Snapshot parameters,
        int objectId,
        AnimatorStateInfo layer0,
        LayerTransition transition,
        float animatorSpeed,
        bool hasStateRequest,
        int stateRequestHash,
        float stateRequestDuration,
        float stateRequestOffset,
        bool stateRequestNormalized)
    {
        _valid = true;
        _parameters = parameters;
        _objectId = objectId;
        _layer0 = layer0;
        _transition = transition;
        _animatorSpeed = animatorSpeed;
        _hasStateRequest = hasStateRequest;
        _stateRequestHash = stateRequestHash;
        _stateRequestDuration = stateRequestDuration;
        _stateRequestOffset = stateRequestOffset;
        _stateRequestNormalized = stateRequestNormalized;
    }

    /// <summary>Capture from <paramref name="animator"/> before avatar build / rebind.</summary>
    public static bool TryCapture(Animator animator, BaseAnimationController owner, out MotionSnapshot snapshot)
    {
        snapshot = default;
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;

        if (!AnimatorNonTriggerParameters.CanSample(animator))
            return false;

        AnimatorStateInfo layer0 = animator.GetCurrentAnimatorStateInfo(0);
        LayerTransition transition = LayerTransition.Capture(animator, layer0);
        AnimatorNonTriggerParameters.Snapshot parameters = AnimatorNonTriggerParameters.Capture(animator);
        float speed = animator.speed;

        int objectId = owner != null ? owner.ObjectId : AnimatorUtils.GetObjectId(animator);
        bool hasRequest = false;
        int reqHash = 0;
        float reqDuration = 0f;
        float reqOffset = 0f;
        bool reqNormalized = false;
        if (owner != null)
            owner.TryGetStateRequestOfThisFrame(
                out hasRequest, out reqHash, out reqDuration, out reqOffset, out reqNormalized);

        snapshot = new MotionSnapshot(
            parameters,
            objectId,
            layer0,
            transition,
            speed,
            hasRequest,
            reqHash,
            reqDuration,
            reqOffset,
            reqNormalized);
        return true;
    }

    public void ApplyTo(Animator animator)
    {
        if (!_valid || animator == null)
            return;

        if (_parameters != null)
            AnimatorNonTriggerParameters.Restore(animator, _parameters, _objectId);

        if (_layer0.fullPathHash != 0)
        {
            animator.Play(_layer0.fullPathHash, 0, _layer0.normalizedTime);
            animator.Update(0f);
            if (ReissueStateRequest(animator) || _transition.Restore(animator))
                animator.Update(0f);
        }

        AnimPlayback.SetAnimatorSpeed(animator, _animatorSpeed);
    }

    public void ApplyTo(AnimatorControllerPlayable playable, PlayableGraph graph, BaseAnimationController owner)
    {
        if (!_valid || !playable.IsValid())
            return;

        if (_parameters != null)
            AnimatorNonTriggerParameters.RestoreToControllerPlayable(_parameters, playable, _objectId);

        playable.SetSpeed(AbnormalAnimFreezeGate.ClampSpeed(owner != null ? owner.GetAnimator() : null, _animatorSpeed));

        if (_layer0.fullPathHash != 0)
        {
            playable.Play(_layer0.fullPathHash, 0, _layer0.normalizedTime);
            if (graph.IsValid())
                graph.Evaluate(0f);

            if (ReissueStateRequest(playable) || _transition.Restore(playable))
            {
                if (graph.IsValid())
                    graph.Evaluate(0f);
            }
        }
    }

    bool ReissueStateRequest(Animator animator)
    {
        if (!_hasStateRequest || animator == null)
            return false;
        if (_stateRequestNormalized)
            animator.CrossFade(_stateRequestHash, _stateRequestDuration, 0);
        else
            animator.CrossFadeInFixedTime(_stateRequestHash, _stateRequestDuration, 0, _stateRequestOffset);
        return true;
    }

    bool ReissueStateRequest(AnimatorControllerPlayable playable)
    {
        if (!_hasStateRequest || !playable.IsValid())
            return false;
        if (_stateRequestNormalized)
            playable.CrossFade(_stateRequestHash, _stateRequestDuration, 0, 0f);
        else
            playable.CrossFadeInFixedTime(_stateRequestHash, _stateRequestDuration, 0, _stateRequestOffset);
        return true;
    }

    /// <summary>Base-layer transition in flight captured from the Animator.</summary>
    public readonly struct LayerTransition
    {
        readonly bool _active;
        readonly int _nextHash;
        readonly float _remainingSeconds;
        readonly float _nextOffsetSeconds;

        LayerTransition(int nextHash, float remainingSeconds, float nextOffsetSeconds)
        {
            _active = true;
            _nextHash = nextHash;
            _remainingSeconds = remainingSeconds;
            _nextOffsetSeconds = nextOffsetSeconds;
        }

        public static LayerTransition Capture(Animator animator, AnimatorStateInfo current)
        {
            if (animator == null || !animator.IsInTransition(0))
                return default;
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            AnimatorTransitionInfo info = animator.GetAnimatorTransitionInfo(0);
            float total = info.durationUnit == DurationUnit.Fixed ? info.duration : info.duration * current.length;
            float remaining = Mathf.Max(0f, total * (1f - info.normalizedTime));
            return new LayerTransition(next.fullPathHash, remaining, next.normalizedTime * next.length);
        }

        public bool Restore(Animator animator)
        {
            if (!_active || animator == null)
                return false;
            animator.CrossFadeInFixedTime(_nextHash, _remainingSeconds, 0, _nextOffsetSeconds);
            return true;
        }

        public bool Restore(AnimatorControllerPlayable playable)
        {
            if (!_active || !playable.IsValid())
                return false;
            playable.CrossFadeInFixedTime(_nextHash, _remainingSeconds, 0, _nextOffsetSeconds);
            return true;
        }
    }
}