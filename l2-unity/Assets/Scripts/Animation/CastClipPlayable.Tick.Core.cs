using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    public void Tick(float stepSeconds = -1f)
    {
        if (IsAbnormalMotionFrozen())
        {
            ApplyFrozenPlayableSpeeds();
            return;
        }

        float blendStep = stepSeconds >= 0f ? stepSeconds : Time.deltaTime;
        if (_blendDuration > 0f)
        {
            AdvanceMixerBlend(blendStep);
            if (_pendingDeactivate)
            {
                return;
            }
        }

        if (_active && _finished && _heldSince >= 0f && Now - _heldSince > HandoffGraceSeconds
            && !PhaseManager.HasLiveSkillRun(_objectId))
        {
            _heldSince = -1f;
            Stop(LocomotionCrossFadeDefaults.RemoteStopDuration, CastClipExitReason.Completed);
            if (_pendingDeactivate)
                return;
        }

        if (!_active || _finished)
        {
            return;
        }

        if (!_clipPlayable.IsValid())
        {
            // Invalid playable mid-phase: mark Broken and stop visually, never notify Completed.
            Stop(0f, CastClipExitReason.Broken);
            return;
        }

        if (_oneShot)
        {
            if (Now - _enterTime >= _clipLength)
                Stop();
            return;
        }

        float clipTime = (float)_clipPlayable.GetTime();
        if (clipTime + 0.0001f < _lastSample)
        {
            clipTime = _clipLength;
        }

        _lastSample = clipTime;
        DispatchEvents(clipTime);

        float localElapsed = Now - _enterTime;
        float speed = Mathf.Max(0.0001f, _speed);
        float wallNeed = _clipLength / speed;
        bool wallDone = localElapsed >= wallNeed;
        float norm = _clipLength > 0.0001f ? clipTime / _clipLength : 1f;
        bool normDone = _spAtkCombat
            ? SpAtkCombatPhaseDone(clipTime)
            : norm >= PhaseDoneNormalizedTime;
        if (!wallDone && !normDone)
        {
            return;
        }

        bool finalPhase = _finalPhase;
        bool finishedShot = _finalShot;
        string finishedName = _finishName;
        _finished = true;
        if (_clipPlayable.IsValid())
        {
            _clipPlayable.SetSpeed(0f);
        }

        MagicGaitTrace.EventId(_objectId, "CastClip.phaseDone",
            "finishName=" + finishedName +
            " finalShot=" + finishedShot +
            " finalPhase=" + finalPhase +
            " norm=" + norm.ToString("F3") +
            " wallDone=" + wallDone);

        // Finish this phase's own state first: nothing below may depend on what the notification does.
        if (finishedShot)
        {
            SwitchToIdle();
        }
        else if (_spAtkCombat)
        {
            PhaseManager.SetStatePAtkSpeed(_objectId, 1f, "CastClipPlayable.phaseDone");
        }

        _spAtkCombat = false;
        int skillId = EntityActionSkill.RequireCastData(_objectId, "CastClip.phaseDone").SkillId;
        IAnimationManager animations = PhaseManager;
        PhaseToken completedToken = _phaseToken;
        // Remote stance crossfade is owned by CompleteSkillRunPresentation (#2291); local final shot uses SwitchToIdle.
        bool crossfadeBase = finalPhase && EntityActionSkill.IsLocalPlayer(_objectId) && !finishedShot;

        if (!finalPhase)
            _heldSince = Now;
        else
            _heldSince = -1f;

        if (finalPhase)
        {
            float blendOut = ResolveStanceExitBlendOut(skillId, crossfadeBase);
            Stop(blendOut, CastClipExitReason.Completed);
        }

        animations?.NotifyMagicPhaseFinished(completedToken, finishedName);

        // Mid-chain overlay release when nothing preempts: the next cast-graph TryPlay* (continuous
        // handoff), ReleaseCastOverlayWhenLeavingCastGraph (animator combat or unplayable skip), or
        // HandoffGraceSeconds while the skill run is no longer live (#2739).
    }

    private void DispatchEvents(float clipTime)
    {
        if (_events == null || _eventFired == null || _owner == null)
        {
            return;
        }

        for (int i = 0; i < _events.Length; i++)
        {
            if (_eventFired[i] || clipTime < _events[i].time)
            {
                continue;
            }

            _eventFired[i] = true;
            string payload = _events[i].stringParameter;
            string fn = _events[i].functionName;
            if ((_finalShot || _spAtkCombat) && (fn == "OnAnimationShoot" || fn == "AttackShot"))
                SkillCastSound.NotifyReleaseFromAnimation(_objectId);
            switch (fn)
            {
                case "OnAnimationShoot":
                    _owner.OnAnimationShoot(payload);
                    break;
                case "OnAnimationComplete":
                    _owner.OnAnimationComplete(payload);
                    break;
                case "AttackShot":
                    _owner.AttackShot(payload);
                    break;
                case "OnAnimationHit":
                    _owner.OnAnimationHit(payload);
                    break;
                case "OnAnimationAttackHitEnd":
                    _owner.OnAnimationAttackHitEnd(payload);
                    break;
                case "OnAnimationLoadArrow":
                    _owner.OnAnimationLoadArrow(payload);
                    break;
            }
        }
    }
}
