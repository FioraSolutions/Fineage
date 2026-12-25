using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Threading.Tasks;
using UnityEngine;

public interface IAnimationManager : IAnimationRoster
{
    /// <returns>The new pawn generation; the owner keeps it and hands it back to UnregisterController.</returns>
    public EntityHandle RegisterController(int objectId, IAnimationController controller, ILocomotionActor actor);
    IAnimationController GetRegisteredController(int objectId);

    void PlayAnimation(int objectId , string animationName , bool disableTriggerAfterStart);

    /// <summary>
    /// <see cref="PlayAnimation"/> without a blend: the resolved locomotion state is entered immediately
    /// (spawn idle, so the first frame is not the default wait_hand pose).
    /// </summary>
    void SnapAnimation(int objectId, string animationName);
    public void PlayAnimationTrigger(int objectId , string triggerName);

    /// <summary>
    /// The body a physical skill plan is resolved for (#2168): race, weapon token, template states and clip
    /// source of this registered pawn. Throws naming the object id when the pawn has no registered body.
    /// </summary>
    SkillBodyProfile BodyProfileOf(int objectId);

    /// <summary>
    /// Plays one phase of a <see cref="SkillExecutionPlan"/> (combat state or cast override slot, as the
    /// plan says) under <paramref name="run"/>'s lease and awaits its end; phase id = the plan index.
    /// The result says why it ended: <see cref="PhaseAwaitResult.Completed"/> (the chain advances),
    /// <see cref="PhaseAwaitResult.Preempted"/> (a newer cast took the track) or
    /// <see cref="PhaseAwaitResult.Cancelled"/> (this pawn's cast was cancelled). A combat phase plays the
    /// state the plan resolved; an authored-but-missing take (<see cref="CombatPhaseStatus.MissingClip"/>) is
    /// reported and Completed — the original client had nothing to play, so it is not a cancel.
    /// </summary>
    Task<PhaseAwaitResult> AsyncPlayPlannedPhase(RunLease run, SkillPlanPhase phase);

    /// <summary>
    /// SMB magic phase end — completes runner await without clip OnAnimationComplete.
    /// </summary>
    void NotifyMagicPhaseFinished(PhaseToken token, string phaseName);

    /// <summary>
    /// The token of the phase lease live on this pawn right now, captured by a playable / SMB when its
    /// playback starts and handed back with its finish. Default when no phase is awaited.
    /// </summary>
    PhaseToken CapturePlaybackToken(int objectId);

    /// <summary>
    /// OnStateEnter of a phase state behaviour: records the enter (ordinal) and binds it to the phase it
    /// plays for (the live one, or the next Acquire if the enter came first). Default when unregistered.
    /// </summary>
    PhaseToken RecordStateEnter(int objectId, string stateName);

    /// <summary>
    /// Authoritative end of this pawn generation's current run and its awaited phase (also between
    /// phases) (zone <c>MagicSkillCanceled</c>,
    /// Escape, pose/stun/death, despawn). The await returns <see cref="PhaseAwaitResult.Cancelled"/>,
    /// so the run exits through its single exit as a cancelled cast. A stale handle (despawned pawn
    /// or an older generation of a respawned one) or an empty track is a no-op and returns false.
    /// </summary>
    bool CancelAnimationTrack(EntityHandle entity, PhaseAwaitResult cause, string reason);

    /// <summary>The pawn's current generation handle; false when it is not registered.</summary>
    bool TryGetEntityHandle(int objectId, out EntityHandle handle);

    /// <summary>
    /// Registers run <paramref name="runId"/> on the pawn's current generation before its first phase
    /// (a previous live run of the pawn ends Preempted). Unregistered pawn: throws.
    /// </summary>
    RunLease BeginRun(int objectId, long runId);

    /// <summary>The run's own exit (idempotent).</summary>
    void EndRun(RunLease run);

    /// <summary>Hands the run its plan (the runner, once, right after <see cref="BeginRun"/>).</summary>
    void SetRunPlan(RunLease run, SkillExecutionPlan plan);

    /// <summary>The one clock of the track: phase awaits (cast playable walls) and the run watchdog read it (#2226 5b S4).</summary>
    IAnimationClock Clock { get; }

    /// <summary>The run watchdog's per-frame step for <paramref name="objectId"/>: an overdue run ends Expired, track only.</summary>
    void ExpireOverdueRun(int objectId);

    /// <summary>
    /// The plan phase the pawn's live run is playing now: its speed and state index. The source for playbacks the runner
    /// starts (cast playable). Read through <see cref="RunPhaseSpeedLookup"/>, which owns the "missing" rule.
    /// </summary>
    RunPhaseSpeedStatus TryGetLivePhase(int objectId, out SkillPlanPhase phase);

    /// <summary>Phase count of the pawn's live skill run plan (for final-phase blend-out on any plan length).</summary>
    RunPhaseSpeedStatus TryGetLivePlanPhaseCount(int objectId, out int phaseCount);

    /// <summary>The plan phase at the live run's phase cursor, held between phases (#2178).</summary>
    RunPhaseSpeedStatus TryGetRunCursorPhase(int objectId, out SkillPlanPhase phase);

    /// <summary>
    /// The speed of cast state <paramref name="stateIndex"/> in the plan of the pawn's live run: for state behaviours,
    /// which know their own state, not the run's phase. Read through <see cref="RunPhaseSpeedLookup"/>.
    /// </summary>
    RunPhaseSpeedStatus TryGetRunStateSpeed(int objectId, int stateIndex, out float speed);

    /// <summary>
    /// The wall seconds of cast state <paramref name="stateIndex"/> in the plan of the pawn's live run (#2178).
    /// Read through <see cref="RunPhaseSpeedLookup"/>.
    /// </summary>
    RunPhaseSpeedStatus TryGetRunStateWall(int objectId, int stateIndex, out float wallSeconds);

    /// <summary>
    /// True when <paramref name="run"/> is still the pawn's current run of the same generation. A
    /// run's exit asks this (and only this) before it resets the pawn's speed.
    /// </summary>
    bool IsTrackOwnedByRun(RunLease run);

    /// <summary>True while the pawn's current skill run has not yet exited (still between or within phases).</summary>
    bool HasLiveSkillRun(int objectId);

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
    /// <summary>The run exit's restore of <paramref name="objectId"/>'s animator speed (through <see cref="AnimPlayback.RestoreAnimatorSpeed"/>).</summary>
    public void RestoreAnimatorSpeed(int objectId);

    /// <summary>Locomotion state (wait / atkwait_* ) after a skill run for this pawn.</summary>
    string ResolveSkillRunStanceState(int objectId);

    /// <summary>Skill-end stance crossfade and cast overlay blend-out (#2291).</summary>
    void CompleteSkillRunPresentation(int objectId, SkillExecutionPlan plan, SkillRunEnd end);

    /// <summary>Ends a live skill run as <see cref="PhaseAwaitResult.Moved"/> and blends out the cast overlay (#2809).</summary>
    void ReleaseBodyToLocomotion(int objectId, float fadeDuration);
    float ApplyLinearMeleePAtkSpeed(int objectId, string animName, float clipLengthSec);
    void SetPAtkSpeed(int objectId, float patkspd);

    /// <summary>patkspd of a SpAtk/jatk state behaviour through the one run-plan rule (#2178). See AnimationManager.SetStatePAtkSpeed.</summary>
    void SetStatePAtkSpeed(int objectId, float ownSpeed, string who);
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

