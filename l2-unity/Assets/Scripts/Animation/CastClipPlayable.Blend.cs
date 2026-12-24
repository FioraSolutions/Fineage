using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    float _mixerWeight0 = 1f;
    float _mixerWeight1;
    float _blendFrom0 = 1f;
    float _blendFrom1;
    float _blendTo0 = 1f;
    float _blendTo1;
    float _blendDuration;
    float _blendElapsed;
    bool _pendingDeactivate;

    void ApplyMixerWeights(float w0, float w1)
    {
        _mixerWeight0 = w0;
        _mixerWeight1 = w1;
        if (_mixer.IsValid())
        {
            _mixer.SetInputWeight(0, w0);
            _mixer.SetInputWeight(1, w1);
        }
    }

    void BeginMixerBlend(float to0, float to1, float seconds)
    {
        if (seconds <= 0.0001f || !_mixer.IsValid())
        {
            ApplyMixerWeights(to0, to1);
            return;
        }

        _blendFrom0 = _mixerWeight0;
        _blendFrom1 = _mixerWeight1;
        _blendTo0 = to0;
        _blendTo1 = to1;
        _blendDuration = seconds;
        _blendElapsed = 0f;
    }

    /// <summary>
    /// Mid-chain cast phases hand off on the overlay without dipping base-layer weight to zero (#2739).
    /// The first phase still blends from idle using retail entry seconds.
    /// </summary>
    bool ShouldUseContinuousOverlayHandoff()
    {
        if (!_mixer.IsValid())
            return false;

        if (_mixerWeight1 > 0.5f)
            return true;

        return _blendDuration > 0f && _blendTo1 > 0.5f;
    }

    void BeginCastOverlayEntry(int skillId, string sequenceName, bool continuousHandoff)
    {
        float entryBlend = SkillRunBlend.ResolveCastClipEntrySeconds(skillId, sequenceName);
        if (continuousHandoff)
            BeginMixerBlend(0f, 1f, 0f);
        else
        {
            ApplyMixerWeights(1f, 0f);
            BeginMixerBlend(0f, 1f, entryBlend);
        }
    }

    /// <summary>Advances an in-flight mixer blend. Returns true when a pending Stop finished blending.</summary>
    bool AdvanceMixerBlend(float deltaSeconds)
    {
        if (_blendDuration <= 0f)
        {
            return false;
        }

        _blendElapsed += deltaSeconds;
        float t = Mathf.Clamp01(_blendElapsed / _blendDuration);
        ApplyMixerWeights(
            Mathf.Lerp(_blendFrom0, _blendTo0, t),
            Mathf.Lerp(_blendFrom1, _blendTo1, t));

        if (t < 1f)
        {
            return false;
        }

        _blendDuration = 0f;
        if (_pendingDeactivate)
        {
            _pendingDeactivate = false;
            FinishStopImmediate();
            return true;
        }

        return false;
    }

    void FinishStopImmediate()
    {
        _oneShot = false;
        _active = false;
        _finished = true;
        if (!_ready)
        {
            return;
        }

        ApplyMixerWeights(1f, 0f);
        if (_clipPlayable.IsValid())
        {
            _clipPlayable.SetSpeed(0f);
        }

        if (_controllerPlayable.IsValid())
        {
            _controllerPlayable.SetSpeed(ClampPlayableSpeed(1f));
        }
    }
}