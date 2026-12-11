using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Threading.Tasks;
using UnityEngine;

public interface IAnimationManager : IAnimationRoster
{
    public void RegisterController(int objectId, IAnimationController controller, ILocomotionActor actor);
    public void UnregisterController(int objectId);
    IAnimationController GetRegisteredController(int objectId);

    void PlayAnimation(int objectId , string animationName , bool disableTriggerAfterStart);
    public void PlayAnimationTrigger(int objectId , string triggerName);

    /// <summary>
    /// Plays one phase and awaits its end. The result says why it ended:
    /// <see cref="PhaseAwaitResult.Completed"/> (the chain advances),
    /// <see cref="PhaseAwaitResult.Preempted"/> (a newer cast took the track) or
    /// <see cref="PhaseAwaitResult.Cancelled"/> (this pawn's cast was cancelled). An authored-but-
    /// missing take is reported as Completed — the miss is logged on the resolution itself and the
    /// original client had nothing to play, so it is not a cancel and not a supersede.
    /// </summary>
    Task<PhaseAwaitResult> AsyncPlayAnimationTrigger(int objectId, string animationName);
    /// <returns>Completed = clip finished; Preempted = a newer cast took the track; Cancelled = this pawn's cast was cancelled.</returns>
    Task<PhaseAwaitResult> AsyncPlayAnimationRaceOverrides(int objectId, string tiggerName , string overrideAnimationName);
    /// <returns>Completed = finish event received; Preempted / Cancelled as above.</returns>
    Task<PhaseAwaitResult> AsyncAwaitOverrideAnimationFinish(int objectId, string expectedFinishName);

    /// <summary>
    /// SMB magic phase end — completes runner await without clip OnAnimationComplete.
    /// </summary>
    void NotifyMagicPhaseFinished(int objectId, string phaseName);

    /// <summary>
    /// Authoritative cancel of whatever phase this pawn is awaiting (stun, death, Escape,
    /// <c>MagicSkillCanceled</c>, despawn). The await returns
    /// <see cref="PhaseAwaitResult.Cancelled"/>, so the run exits through its single exit as a
    /// cancelled cast instead of waiting for a finish event that will never come.
    /// </summary>
    void CancelPendingPhase(int objectId, string reason);
    /// <summary>
    /// True while this pawn has a phase await registered. A run asks at its end: its own await is
    /// already settled and removed by then, so a registered await belongs to a newer run that took
    /// the track.
    /// </summary>
    bool HasPendingPhaseAwait(int objectId);

    public float[] GetOverrideClipsDurations(int objectId, string[] cycle);
    public float GetOverrideEventTimeByName(int objectId, string[] cycle , string eventName);
    void PlayOriginalAnimation(int objectId , string animationName);
    string GetCurrentAnimationName(int objectId);
    string GetLastAnimationName(int objectId);
    void StopCurrentAnimation(int objectId , string paramName , string runName = "");
    /// <summary>Npc_Basic / Monster_Basic bare-state playback (npc + monster).</summary>
    void PlayCreatureAnimation(int objectId, string animationName);
    void PlayCreatureAnimation(int objectId, string animationName, float? fixedDuration);
    void StopCreatureCurrentAnimation(int objectId, string animationName);

    [System.Obsolete("Use PlayCreatureAnimation")]
    void PlayMonsterAnimation(int objectId, string animationName);
    [System.Obsolete("Use PlayCreatureAnimation")]
    void PlayMonsterAnimation(int objectId, string animationName, float? fixedDuration);
    [System.Obsolete("Use StopCreatureCurrentAnimation")]
    void StopMonsterCurrentAnimation(int objectId, string animationName);
    Dictionary<string, float> PlayerGetAllFloat(int objectId);
    void PlayerSetAllFloat(int objectId , Dictionary<string, float> floatValues);
    public AnimationEventsBase  GetAnimationEvents(int objectId);
    public void SetSpTimeAtk(int objectId , int timeAtk);
    public void ResetPlayerAnimatorSpeed(int objectId, float speed = 1f);
    float ApplyLinearMeleePAtkSpeed(int objectId, string animName, float clipLengthSec);
    void SetPAtkSpeed(int objectId, float patkspd);
    /// <summary>
    /// Play a clip on the shared motion graph. Bone scale stays at the bind pose captured when the graph binds.
    /// </summary>
    void PlayMotionClip(IAnimationController controller, AnimationClip clip);
    /// <summary>Raw animator state (death/rebirth/etc). Prefer <see cref="PlayGesture"/> for social/pickup.</summary>
    float PlayExactAnimatorState(int objectId, string stateName, bool snapToEnd = false);

    bool TryPlayExactAnimatorState(int objectId, string stateName, out float duration);
    /// <summary>Gesture channel (<see cref="AnimPlayback"/>): pickup, social — authored timing, not run/atk speed.</summary>
    float PlayGesture(int objectId, string stateName);
}

