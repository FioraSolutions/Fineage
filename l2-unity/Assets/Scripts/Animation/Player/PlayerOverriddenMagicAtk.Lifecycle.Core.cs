using UnityEngine;

public partial class PlayerOverriddenMagicAtk : StateMachineBehaviour
{
    /// <summary>This state enter (generation + ordinal); its finish can complete only the phase this enter is bound to.</summary>
    PhaseToken _phaseToken;

    void ResetPerEnterFields()
    {
        _phaseToken = default;
        _isSwitchIdle = false;
        _phaseFinished = false;
        _forcedShotTriggered = false;
        _stateEnterTime = Time.time;
        _lastExitDiagLogTime = -1f;
        _castData = null;
        _eventLogged = false;
        _clipLengthAtEnter = 0f;
        _eventTimeInClip = 0f;
        _graphOwnedVisit = false;
    }

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        _objectId = AnimatorUtils.GetObjectId(animator);
        ResetPerEnterFields();
        IAnimationManager roster = Animations(animator);
        if (roster == null)
            return;
        _graphOwnedVisit = MagicCastMotionOwnership.CastGraphOwnsPhases(_objectId, roster);
        if (_graphOwnedVisit)
            return;

        // The same name the finish reports (parameterName).
        _phaseToken = roster.RecordStateEnter(_objectId, parameterName);
        _castData = EntityActionSkill.ResolveCastData(_objectId);
        // The speed of this state comes from the plan of the run that plays it (#2178); a late enter after the run ended is
        // RunPhaseSpeedLookup's one warning (the state keeps the neutral animator speed 1); an enter before the runner handed
        // the plan over throws.
        float targetSpeed = 1.0f;
        if (stateIndex >= 0 && stateIndex <= 2 &&
            RunPhaseSpeedLookup.TryReadState(
                roster, _objectId, stateIndex, "PlayerOverriddenMagicAtk " + parameterName, out float planSpeed))
            targetSpeed = planSpeed;

        AnimPlayback.SetAnimatorSpeed(animator, targetSpeed);

        // ПОЛУЧАЕМ ВРЕМЯ ИВЕНТА
        AnimationClip clip = AnimationDataCache.GetActiveClip(animator, layerIndex);
        _clipLengthAtEnter = clip != null ? clip.length : stateInfo.length;
        if (clip != null)
        {
            _eventTimeInClip = AnimationDataCache.GetEventTimeByName(animator, clip, "OnAnimationShoot");
        }

        StopAnimationTrigger(animator, parameterName);

        // Debug.Log(
            // $"[MAGIC_ENTER] state={parameterName} idx={stateIndex} final={isFinalShotState} " +
            // $"now={Time.time:F3} castDataNull={(_castData == null)} " +
            // $"castDataHash={(_castData != null ? _castData.GetHashCode().ToString() : "null")} " +
            // $"start={(_castData != null ? _castData.StartTime.ToString("F3") : "null")} " +
            // $"hit={(_castData != null ? _castData.HitTime.ToString("F3") : "null")} " +
            // $"flight={(_castData != null ? _castData.FlightTime.ToString("F3") : "null")} " +
            // $"shootAt={(_castData != null ? _castData.serverTimeToShoot.ToString("F3") : "null")} " +
            // $"globalAtEnter={(_castData != null ? (Time.time - _castData.StartTime).ToString("F3") : "null")} " +
            // $"animSpeed={animator.speed:F3} clipLen={_clipLengthAtEnter:F3} " +
            // $"exitGate=wall|norm>={PhaseDoneNormalizedTime:F2}→NotifyPhase{(isFinalShotState ? "+SwitchToIdle" : "")} " +
            // $"animId={animator.GetInstanceID()}");

    }
}
