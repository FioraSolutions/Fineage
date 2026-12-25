using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    public void Bind(BaseAnimationController owner, Animator animator)
    {
        Dispose();
        _owner = owner;
        _animator = animator;
        if (owner == null || animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        // Building a missing Avatar rebinds the Animator (MotionGraphAvatar.Ensure), which drops the state it is
        // in back to the default wait_hand. A remote player binds its graph lazily, after the spawn snap already put
        // it in wait_<weapon>, so remember that state and transition before the avatar is built.
        bool canSampleBeforeAvatar = animator.isActiveAndEnabled;
        AnimatorStateInfo beforeAvatar = default;
        LayerTransition transitionBeforeAvatar = default;
        if (canSampleBeforeAvatar && (animator.avatar == null || !animator.avatar.isValid))
        {
            beforeAvatar = animator.GetCurrentAnimatorStateInfo(0);
            transitionBeforeAvatar = LayerTransition.Capture(animator, beforeAvatar);
        }

        MotionGraphAvatar.Ensure(animator);
        if (animator.avatar == null || !animator.avatar.isValid)
        {
            throw new InvalidOperationException(
                "[MotionPipeline] Animator '" + animator.name +
                "' has no Avatar — the shared motion graph was not bound, so a clip would inflate the mesh.");
        }

        // Sample bind scale, then put the controller back so a mid-walk cast does not restart it.
        // Pooled NPCs bind while inactive during InitializeNpcAnimation; skip inactive Animator API calls (#2599).
        bool canSampleAnimator = animator.isActiveAndEnabled;
        AnimatorStateInfo playing = default;
        LayerTransition transition = default;
        ParameterSample[] saved = null;
        if (canSampleAnimator)
        {
            if (beforeAvatar.fullPathHash != 0)
            {
                playing = beforeAvatar;
                transition = transitionBeforeAvatar;
            }
            else
            {
                playing = animator.GetCurrentAnimatorStateInfo(0);
                transition = LayerTransition.Capture(animator, playing);
            }
            AnimatorControllerParameter[] parameters = animator.parameters;
            saved = new ParameterSample[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                AnimatorControllerParameter parameter = parameters[i];
                saved[i] = new ParameterSample
                {
                    hash = parameter.nameHash,
                    type = parameter.type,
                    floatValue = parameter.type == AnimatorControllerParameterType.Float
                        ? animator.GetFloat(parameter.nameHash) : 0f,
                    intValue = parameter.type == AnimatorControllerParameterType.Int
                        ? animator.GetInteger(parameter.nameHash) : 0,
                    boolValue = parameter.type == AnimatorControllerParameterType.Bool
                        && animator.GetBool(parameter.nameHash),
                };
            }

            animator.Rebind();
        }

        var boneHandles = new System.Collections.Generic.List<TransformStreamHandle>();
        var boneScales = new System.Collections.Generic.List<Vector3>();
        MotionBoneScale.BindBones(animator, boneHandles, boneScales);

        if (saved != null)
        {
            for (int i = 0; i < saved.Length; i++)
            {
                ParameterSample sample = saved[i];
                switch (sample.type)
                {
                    case AnimatorControllerParameterType.Float:
                        animator.SetFloat(sample.hash, sample.floatValue);
                        break;
                    case AnimatorControllerParameterType.Int:
                        animator.SetInteger(sample.hash, sample.intValue);
                        break;
                    case AnimatorControllerParameterType.Bool:
                        animator.SetBool(sample.hash, sample.boolValue);
                        break;
                }
            }
        }

        if (canSampleAnimator && playing.fullPathHash != 0)
        {
            animator.Play(playing.fullPathHash, 0, playing.normalizedTime);
            animator.Update(0f);
            // Rebind dropped the layer's transition: a state request of this frame (not evaluated yet) wins, else the
            // transition that was already running resumes where it was.
            if (owner.ReissueStateRequestOfThisFrame(animator) || transition.Restore(animator))
                animator.Update(0f);
        }

        _graph = PlayableGraph.Create(animator.name + ".CastClip");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        try
        {
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _controllerPlayable = AnimatorControllerPlayable.Create(_graph, animator.runtimeAnimatorController);
            _graph.Connect(_controllerPlayable, 0, _mixer, 0);
            _mixer.SetInputWeight(0, 1f);
            _mixer.SetInputWeight(1, 0f);

            _scaleLock = MotionBoneScale.Create(_graph, boneHandles, boneScales, animator.applyRootMotion);
            _graph.Connect(_mixer, 0, _scaleLock.Playable, 0);
            _scaleLock.Playable.SetInputWeight(0, 1f);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "CastClip", animator);
            output.SetSourcePlayable(_scaleLock.Playable);
            _graph.Play();
            _ready = true;
            MatchAnimatorState(commit: false);
            ApplyFrozenPlayableSpeeds();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    struct ParameterSample
    {
        public int hash;
        public AnimatorControllerParameterType type;
        public float floatValue;
        public int intValue;
        public bool boolValue;
    }

    /// <summary>Base-layer transition in flight: next state, time left of the blend, and where the next state is.</summary>
    readonly struct LayerTransition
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
