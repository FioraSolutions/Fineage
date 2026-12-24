using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    private const float SpAtkSwitchToIdleNorm = 0.92f;

    /// <summary>
    /// Plays a SpAtk swing clip on the cast graph when the animator template has no state.
    /// Dispatches clip events (AttackShot, …) and completes the skill await with
    /// <paramref name="phaseStateName"/>.
    /// </summary>
    public bool TryPlaySpAtkCombat(AnimationClip clip, string phaseStateName)
    {
        if (!IsGraphAlive)
            Bind(_owner, _animator);

        if (!IsGraphAlive || _animator == null || clip == null || string.IsNullOrEmpty(phaseStateName))
            return false;

        _objectId = _animator.GetInteger(AnimatorUtils.OBJECT_ID);
        if (_objectId == 0)
        {
            Debug.LogError(
                "[CastClip] animator '" + _animator.name + "' objectId=0 before SpAtk phase '" + phaseStateName +
                "' — RegisterAnimation / spawn idle bootstrap must set AnimatorUtils.OBJECT_ID after Rebind");
            return false;
        }

        PreemptActivePlaybackIfNeeded();
        _phaseNotified = false;
        _phaseToken = Animations != null ? Animations.CapturePlaybackToken(_objectId) : default;
        _castData = EntityActionSkill.RequireCastData(_objectId, "CastClip.TryPlaySpAtkCombat phase=" + phaseStateName);
        _finishName = phaseStateName;
        _finalShot = false;
        _oneShot = false;
        _spAtkCombat = true;
        _events = clip.events;
        _eventFired = _events != null && _events.Length > 0 ? new bool[_events.Length] : null;
        _speed = ResolveSpAtkSpeed(phaseStateName);
        _clipLength = clip.length;
        BindClock();
        _enterTime = Now;
        _lastSample = 0f;
        _finished = false;

        if (_clipPlayable.IsValid())
        {
            _mixer.DisconnectInput(1);
            _graph.DestroyPlayable(_clipPlayable);
        }

        _clipPlayable = AnimationClipPlayable.Create(_graph, clip);
        _clipPlayable.SetApplyFootIK(false);
        _clipPlayable.SetSpeed(ClampPlayableSpeed(_speed));
        _graph.Connect(_clipPlayable, 0, _mixer, 1);
        int skillId = _castData.SkillId;
        float entryBlend = SkillRunBlend.ResolveCastClipEntrySeconds(skillId, phaseStateName);
        ApplyMixerWeights(1f, 0f);
        BeginMixerBlend(0f, 1f, entryBlend);
        _active = true;

        if (Animations != null)
            Animations.SetPAtkSpeed(_objectId, _speed);

        MagicGaitTrace.EventId(_objectId, "CastClip.TryPlaySpAtkCombat",
            "phase=" + phaseStateName +
            " clip=" + clip.name +
            " len=" + _clipLength.ToString("F3") +
            " speed=" + _speed.ToString("F3"));
        return true;
    }

    /// <summary>
    /// The speed of this swing: the plan phase the run is playing (#2178). The phase index is the plan's
    /// (<see cref="SkillPlanPhase.StateIndex"/>), not a count kept here. Outside a run, or for a cast with no timing data,
    /// it throws (<see cref="RunPhaseSpeedLookup"/>).
    /// </summary>
    float ResolveSpAtkSpeed(string phaseStateName)
    {
        SkillPlanPhase phase = RunPhaseSpeedLookup.ReadPhase(
            Animations, _objectId, "CastClip.TryPlaySpAtkCombat " + phaseStateName);

        _stateIndex = phase.StateIndex;
        _finalPhase = ResolveIsFinalPlanPhase(_objectId, phase);
        // Outside a run ReadPhase above throws; a live run always has its plan, so the speed is the plan's (#2178).
        return phase.Speed;
    }

    bool SpAtkCombatPhaseDone(float clipTime)
    {
        if (_clipLength <= 0.0001f)
            return true;

        float norm = clipTime / _clipLength;
        float localElapsed = Now - _enterTime;
        float wallNeed = _clipLength / Mathf.Max(0.0001f, _speed);
        return norm >= SpAtkSwitchToIdleNorm || localElapsed >= wallNeed;
    }
}