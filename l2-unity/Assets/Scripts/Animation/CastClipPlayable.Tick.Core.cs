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

        if (_phaseNotified)
        {
            TryReleaseMidChainOverlayHeldForHandoff();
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

        if (_phaseNotified)
        {
            return;
        }

        bool finishedShot = _finalShot;
        string finishedName = _finishName;
        _phaseNotified = true;
        _finished = true;
        if (_clipPlayable.IsValid())
        {
            _clipPlayable.SetSpeed(0f);
        }

        MagicGaitTrace.EventId(_objectId, "CastClip.phaseDone",
            "finishName=" + finishedName +
            " finalShot=" + finishedShot +
            " finalPhase=" + _finalPhase +
            " norm=" + norm.ToString("F3") +
            " wallDone=" + wallDone);

        // Finish this phase's own state first: nothing below may depend on what the notification does.
        // The notification resumes the runner synchronously, and that continuation can start the next
        // phase on this object (overwriting _clipPlayable/_active/_spAtkCombat), so the notification
        // is the last statement of this tick: the reorder alone is the fix, no token is needed.
        if (finishedShot)
        {
            SwitchToIdle();
        }
        else if (_spAtkCombat && Animations != null)
        {
            Animations.SetStatePAtkSpeed(_objectId, 1f, "CastClipPlayable.phaseDone");
        }

        _spAtkCombat = false;
        int skillId = EntityActionSkill.RequireCastData(_objectId, "CastClip.phaseDone").SkillId;
        bool crossfadeBase = ShouldCrossfadeBaseOnFinalPhase();
        float blendOut = 0f;
        if (_finalPhase)
            blendOut = ResolveStanceExitBlendOut(skillId, crossfadeBase);

        // Notify once per phase. Mid-chain phases skip Stop when the runner synchronously starts the
        // next cast override (TryPlay clears _finished). Otherwise release the overlay on this tick or
        // on a later tick via TryReleaseMidChainOverlayHeldForHandoff.
        IAnimationManager animations = Animations;
        PhaseToken completedToken = _phaseToken;
        animations?.NotifyMagicPhaseFinished(completedToken, finishedName);

        if (_finalPhase)
        {
            Stop(blendOut, CastClipExitReason.Completed);
        }
        else if (_finished)
        {
            Stop(ResolveStanceExitBlendOut(skillId, crossfadeBaseLayer: false), CastClipExitReason.Completed);
        }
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
            switch (_events[i].functionName)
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