using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;

public sealed partial class CastClipPlayable
{
    public void Stop(float blendOutSeconds = 0f, CastClipExitReason reason = CastClipExitReason.Cancelled)
    {
        _heldSince = -1f;
        LastExitReason = reason;
        MagicGaitTrace.EventId(_objectId, "CastClip.Stop",
            "finishName=" + _finishName + " finalShot=" + _finalShot + " reason=" + reason + " blendOut=" + blendOutSeconds.ToString("F3"));

        if (!_ready)
        {
            FinishStopImmediate();
            return;
        }

        if (blendOutSeconds > 0.0001f && _pendingDeactivate && _blendDuration > 0f && _blendTo1 <= 0.01f)
            return;

        if (blendOutSeconds > 0.0001f && _mixer.IsValid())
        {
            _pendingDeactivate = true;
            BeginMixerBlend(1f, 0f, blendOutSeconds);
            return;
        }

        FinishStopImmediate();
    }

    void MatchAnimatorState()
    {
        if (!_controllerPlayable.IsValid() || _animator == null || !_animator.isActiveAndEnabled)
        {
            return;
        }

        AnimatorControllerParameter[] parameters = _animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            switch (parameter.type)
            {
                case AnimatorControllerParameterType.Float:
                    _controllerPlayable.SetFloat(parameter.nameHash, _animator.GetFloat(parameter.nameHash));
                    break;
                case AnimatorControllerParameterType.Int:
                    _controllerPlayable.SetInteger(parameter.nameHash, _animator.GetInteger(parameter.nameHash));
                    break;
                case AnimatorControllerParameterType.Bool:
                    _controllerPlayable.SetBool(parameter.nameHash, _animator.GetBool(parameter.nameHash));
                    break;
            }
        }

        _controllerPlayable.SetSpeed(ClampPlayableSpeed(1f));
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        _controllerPlayable.Play(state.fullPathHash, 0, state.normalizedTime);
        // The graph's controller takes over the Animator's output: carry a running base-layer transition (death
        // CrossFade, locomotion blend) over too, or the graph plays the source state and the transition is lost.
        LayerTransition.Capture(_animator, state).Restore(_controllerPlayable);
    }
}
