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

/// <summary>Who asks for the speed: it decides what "no live run" means.</summary>
public enum RunPhaseSpeedReader
{
    /// <summary>A playback the runner starts for a phase: it is always inside a live run, so no run is a defect.</summary>
    Playback = 0,

    /// <summary>
    /// An animator state behaviour entering its state: a late exit-time transition can enter after the run ended, which is
    /// not a defect (authored speed), but entering before the runner handed the plan over is.
    /// </summary>
    StateEnter = 1,
}

/// <summary>
/// The one rule for reading a phase speed from the run (#2178): never a silent default. Every reader goes through here;
/// on anything but <see cref="RunPhaseSpeedStatus.Found"/> the cause is logged (error for a defect, warning for the
/// expected late state enter) and the reader's own authored value is returned, so a missing speed is visible and the
/// animation still plays.
/// </summary>
public static class RunPhaseSpeedLookup
{
    /// <summary>The plan phase the pawn's run is playing now (speed, state index of the plan).</summary>
    public static bool TryReadPhase(
        IAnimationManager animations, int objectId, RunPhaseSpeedReader reader, string who, out SkillPlanPhase phase)
    {
        phase = default;
        if (animations == null)
        {
            Debug.LogError("[RunSpeed] " + who + " objectId=" + objectId + ": no animation manager to read the plan speed from");
            return false;
        }

        RunPhaseSpeedStatus status = animations.TryGetLivePhase(objectId, out phase);
        if (status == RunPhaseSpeedStatus.Found)
            return true;

        Report(status, reader, who, objectId, -1);
        return false;
    }

    /// <summary>The plan speed of a cast state (a state behaviour knows its own state, not the run's phase).</summary>
    public static bool TryReadState(
        IAnimationManager animations, int objectId, int stateIndex, RunPhaseSpeedReader reader, string who, out float speed)
    {
        speed = 0f;
        if (animations == null)
        {
            Debug.LogError("[RunSpeed] " + who + " objectId=" + objectId + ": no animation manager to read the plan speed from");
            return false;
        }

        RunPhaseSpeedStatus status = animations.TryGetRunStateSpeed(objectId, stateIndex, out speed);
        if (status == RunPhaseSpeedStatus.Found)
            return true;

        Report(status, reader, who, objectId, stateIndex);
        return false;
    }

    private static void Report(RunPhaseSpeedStatus status, RunPhaseSpeedReader reader, string who, int objectId, int stateIndex)
    {
        string head = "[RunSpeed] " + who + " objectId=" + objectId + (stateIndex >= 0 ? " stateIndex=" + stateIndex : string.Empty) + ": ";
        switch (status)
        {
            case RunPhaseSpeedStatus.NoLiveRun when reader == RunPhaseSpeedReader.StateEnter:
                Debug.LogWarning(head + "state entered with no live run (late transition after the run ended): authored speed");
                break;
            case RunPhaseSpeedStatus.NoLiveRun:
                Debug.LogError(head + "playback started outside a skill run: no plan to take the speed from");
                break;
            case RunPhaseSpeedStatus.RunWithoutPlan:
                Debug.LogError(head + "reached before the run handed its plan over (SetRunPlan): the phase started too early");
                break;
            default:
                Debug.LogError(head + "the live run plays no phase of its plan (" + status + ")");
                break;
        }
    }
}
