using System;
using UnityEngine;

/// <summary>Why a phase speed could (not) be read from the pawn's live run (#2178).</summary>
public enum RunPhaseSpeedStatus
{
    /// <summary>Read from the plan of the pawn's live run.</summary>
    Found = 0,

    /// <summary>The pawn has no live run: nothing is casting, or the run already ended.</summary>
    NoLiveRun = 1,

    /// <summary>A run is live but the runner has not handed it its plan yet (<see cref="IAnimationManager.SetRunPlan"/>).</summary>
    RunWithoutPlan = 2,

    /// <summary>A run with a plan is live but holds no phase lease: nothing of the plan is being played.</summary>
    NoLivePhase = 3,
}

/// <summary>
/// The one rule for reading a phase speed from the run (#2178): never a silent default. A playback the runner starts is always
/// inside a live run with its plan handed over, so anything else is a defect and <see cref="ReadPhase"/> throws with the
/// cause. The one tolerated case is an animator state behaviour entering its state after the run ended (a late exit-time
/// transition): <see cref="TryReadState"/> reports it as a warning and the state keeps its own authored speed.
/// </summary>
public static class RunPhaseSpeedLookup
{
    /// <summary>The plan phase the pawn's run is playing now (speed, state index of the plan). Throws when there is none.</summary>
    public static SkillPlanPhase ReadPhase(IAnimationManager animations, int objectId, string who)
    {
        if (animations == null)
            throw new InvalidOperationException("[RunSpeed] " + who + " objectId=" + objectId + ": no animation manager to read the plan speed from");

        RunPhaseSpeedStatus status = animations.TryGetLivePhase(objectId, out SkillPlanPhase phase);
        if (status != RunPhaseSpeedStatus.Found)
            throw new InvalidOperationException(Describe(status, who, objectId, -1));
        return phase;
    }

    /// <summary>
    /// The plan speed of a cast state (a state behaviour knows its own state, not the run's phase). False only for the late
    /// state enter after the run ended (warning, the state keeps its authored speed); every other cause throws.
    /// </summary>
    public static bool TryReadState(IAnimationManager animations, int objectId, int stateIndex, string who, out float speed)
    {
        speed = 0f;
        if (animations == null)
            throw new InvalidOperationException("[RunSpeed] " + who + " objectId=" + objectId + ": no animation manager to read the plan speed from");

        RunPhaseSpeedStatus status = animations.TryGetRunStateSpeed(objectId, stateIndex, out speed);
        if (status == RunPhaseSpeedStatus.Found)
            return true;
        if (status == RunPhaseSpeedStatus.NoLiveRun)
        {
            Debug.LogWarning(Describe(status, who, objectId, stateIndex));
            return false;
        }

        throw new InvalidOperationException(Describe(status, who, objectId, stateIndex));
    }

    /// <summary>
    /// The plan wall of a cast state (#2178), read like <see cref="TryReadState"/>: false only for the late state update after
    /// the run ended (warning, <paramref name="wallSeconds"/> stays 0, so no global wall ends the phase); any other cause throws.
    /// </summary>
    public static bool TryReadStateWall(IAnimationManager animations, int objectId, int stateIndex, string who, out float wallSeconds)
    {
        wallSeconds = 0f;
        if (animations == null)
            throw new InvalidOperationException("[RunWall] " + who + " objectId=" + objectId + ": no animation manager to read the plan wall from");

        RunPhaseSpeedStatus status = animations.TryGetRunStateWall(objectId, stateIndex, out wallSeconds);
        if (status == RunPhaseSpeedStatus.Found)
            return true;
        if (status == RunPhaseSpeedStatus.NoLiveRun)
        {
            Debug.LogWarning("[RunWall] " + who + " objectId=" + objectId + " stateIndex=" + stateIndex +
                ": phase checked with no live run (late update after the run ended): no global wall");
            return false;
        }

        throw new InvalidOperationException("[RunWall] " + who + " objectId=" + objectId + " stateIndex=" + stateIndex +
            ": reached before the run handed its plan over (SetRunPlan): " + status);
    }

    /// <summary>
    /// The one patkspd rule of the SpAtk/jatk state behaviours (#2178). False means "write nothing": a reset
    /// (exit / SwitchToIdle back to 1) while the pawn has a live skill run, because the next phase sets its own speed
    /// and the run's exit restores the pawn. Otherwise <paramref name="speed"/> is the plan's speed of the phase the run
    /// plays now (<see cref="SkillPlanPhase.Speed"/>) while a skill run plays a phase, and the behaviour's own
    /// <paramref name="ownSpeed"/> only for swings outside any skill run (basic attacks) or a run between two phases.
    /// A run that has not handed its plan over yet throws.
    /// </summary>
    public static bool TryPatkSpeedFor(
        IAnimationManager animations, int objectId, float ownSpeed, bool reset, string who, out float speed)
    {
        speed = ownSpeed;
        if (animations == null)
            return true;
        SkillPlanPhase phase;
        RunPhaseSpeedStatus status = animations.TryGetLivePhase(objectId, out phase);
        switch (status)
        {
            case RunPhaseSpeedStatus.Found:
                speed = phase.Speed;
                return !reset;
            case RunPhaseSpeedStatus.NoLiveRun:
                return true;
            case RunPhaseSpeedStatus.NoLivePhase:
                return !reset;
            default:
                throw new InvalidOperationException("[RunSpeed] " + who + " objectId=" + objectId +
                    ": state entered before the run handed its plan over (SetRunPlan)");
        }
    }

    private static string Describe(RunPhaseSpeedStatus status, string who, int objectId, int stateIndex)
    {
        string head = "[RunSpeed] " + who + " objectId=" + objectId + (stateIndex >= 0 ? " stateIndex=" + stateIndex : string.Empty) + ": ";
        switch (status)
        {
            case RunPhaseSpeedStatus.NoLiveRun when stateIndex >= 0:
                return head + "state entered with no live run (late transition after the run ended): authored speed";
            case RunPhaseSpeedStatus.NoLiveRun:
                return head + "playback started outside a skill run: no plan to take the speed from";
            case RunPhaseSpeedStatus.RunWithoutPlan:
                return head + "reached before the run handed its plan over (SetRunPlan): the phase started too early";
            default:
                return head + "the live run plays no phase of its plan (" + status + ")";
        }
    }
}
