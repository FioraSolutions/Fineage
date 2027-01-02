using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    public CastClipTryPlayResult TryPlay(string overrideAnimName, string phaseTriggerName)
    {
        if (_owner == null)
            return CastClipTryPlayResult.NoOwner;

        // Only the first cast builds the graph. Later casts reuse it.
        if (!IsGraphAlive)
        {
            Bind(_owner, _animator);
        }

        if (!IsGraphAlive)
            return CastClipTryPlayResult.NoGraph;
        if (_animator == null)
            return CastClipTryPlayResult.NoAnimator;
        if (string.IsNullOrEmpty(overrideAnimName))
            return CastClipTryPlayResult.EmptyOverrideName;

        _objectId = _owner.ObjectId;
        if (_objectId == 0)
        {
            Debug.LogError(
                "[CastClip] animator '" + _animator.name + "' objectId=0 before override phase '" +
                phaseTriggerName + "' — RegisterAnimation / spawn idle bootstrap must set BaseAnimationController.ObjectId after Rebind");
            return CastClipTryPlayResult.NoObjectId;
        }

        AnimationClip clip;
        try
        {
            if (_owner.TryGetCharacterRace(out CharacterRaceAnimation race))
                clip = SkillAnimationDatabase.GetOverrideClip(overrideAnimName, race);
            else if (_owner.TryGetRaceTokenForClipLookup(out string raceToken))
                clip = SkillAnimationDatabase.GetOverrideClip(overrideAnimName, raceToken);
            else
                return CastClipTryPlayResult.MissingRaceBody;
        }
        catch (System.Exception ex)
        {
            Debug.LogError(
                "[CastClip] missing override clip slot=" + overrideAnimName + " phase=" + phaseTriggerName +
                " objectId=" + _objectId + ": " + ex.Message);
            return CastClipTryPlayResult.MissingClip;
        }

        bool continuousHandoff = ShouldUseContinuousOverlayHandoff();
        PreemptActivePlaybackIfNeeded();
        _phaseToken = PhaseManager.CapturePlaybackToken(_objectId);
        _castData = EntityActionSkill.RequireCastData(_objectId, "CastClip.TryPlay phase=" + phaseTriggerName);
        SkillAnimationResolver.SetActiveSkill(_castData.SkillId);
        _stateIndex = StateIndex(phaseTriggerName);
        _finalShot = _stateIndex == 2;
        _finalPhase = ResolveIsFinalPlanPhase(_objectId);
        // The phase's own speed from the plan of the run that plays it (#2178); a phase outside a run throws (RunPhaseSpeedLookup).
        _speed = RunPhaseSpeedLookup.ReadPhase(PhaseManager, _objectId, "CastClip.TryPlay " + phaseTriggerName).Speed;
        _clipLength = clip.length;
        BindClock();
        _enterTime = Now;
        _lastSample = 0f;
        _finished = false;
        _spAtkCombat = false;
        _finishName = SkillAnimationDatabase.ResolveOverrideCompletionEventName(phaseTriggerName);
        _events = clip.events;
        _eventFired = _events != null && _events.Length > 0 ? new bool[_events.Length] : null;

        if (_finalShot)
        {
            MagicShotCoordinator.TryStartShot(_objectId, _castData, "playable", out _);
        }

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
        BeginCastOverlayEntry(skillId, overrideAnimName, continuousHandoff);
        _heldSince = -1f;
        _active = true;
        float sinceCast = Time.time - _castData.StartTime;
        float wallPlay = _speed > 0.0001f ? _clipLength / _speed : 0f;
        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] ANIM.phase t=" + sinceCast.ToString("F3") +
            " trigger=" + phaseTriggerName +
            " override=" + overrideAnimName +
            " clip=" + clip.name +
            " len=" + _clipLength.ToString("F3") +
            " speed=" + _speed.ToString("F3") +
            " wallPlay=" + wallPlay.ToString("F3") +
            " idx=" + _stateIndex +
            " animShotAt=" + _castData.AnimationShotAtSeconds.ToString("F3") +
            " sfxShoot=" + _castData.serverTimeToShoot.ToString("F3") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0"));
        MagicGaitTrace.EventId(_objectId, "CastClip.TryPlay",
            "phase=" + phaseTriggerName +
            " override=" + overrideAnimName +
            " clip=" + clip.name +
            " len=" + _clipLength.ToString("F3") +
            " speed=" + _speed.ToString("F3") +
            " finalShot=" + _finalShot);
        return CastClipTryPlayResult.Played;
    }

    public bool PlayOneShot(AnimationClip clip)
    {
        if (!IsGraphAlive)
            Bind(_owner, _animator);
        if (!IsGraphAlive || clip == null)
            return false;
        PreemptActivePlaybackIfNeeded();
        if (_clipPlayable.IsValid())
        {
            _mixer.DisconnectInput(1);
            _graph.DestroyPlayable(_clipPlayable);
        }
        _clipPlayable = AnimationClipPlayable.Create(_graph, clip);
        _clipPlayable.SetApplyFootIK(false);
        _clipPlayable.SetSpeed(ClampPlayableSpeed(1f));
        _graph.Connect(_clipPlayable, 0, _mixer, 1);
        ApplyMixerWeights(0f, 1f);
        _oneShot = true;
        _spAtkCombat = false;
        _speed = 1f;
        _clipLength = clip.length;
        if (!TryBindClock())
            return false;
        _enterTime = Now;
        _lastSample = 0f;
        _finalShot = false;
        _finalPhase = false;
        _events = null;
        _eventFired = null;
        _finished = false;
        _active = true;
        return true;
    }
}