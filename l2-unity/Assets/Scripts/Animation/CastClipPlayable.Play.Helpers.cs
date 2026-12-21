using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;

public sealed partial class CastClipPlayable
{
    public void Stop(float blendOutSeconds = 0f)
    {
        MagicGaitTrace.EventId(_objectId, "CastClip.Stop",
            "finishName=" + _finishName + " finalShot=" + _finalShot + " blendOut=" + blendOutSeconds.ToString("F3"));

        if (!_ready)
        {
            FinishStopImmediate();
            return;
        }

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

        _controllerPlayable.SetSpeed(1f);
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        _controllerPlayable.Play(state.fullPathHash, 0, state.normalizedTime);
    }
}
