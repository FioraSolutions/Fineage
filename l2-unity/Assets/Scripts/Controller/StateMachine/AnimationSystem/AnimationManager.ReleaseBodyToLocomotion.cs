using System.Collections.Generic;
using UnityEngine;

public partial class AnimationManager
{
    struct RunCastDiag
    {
        public float RunStartedAt;
        public int SkillId;
        public float RunDeadlineAt;
    }

    readonly Dictionary<int, long> _bodyReleaseRunId = new Dictionary<int, long>();
    readonly Dictionary<int, RunCastDiag> _runCastDiag = new Dictionary<int, RunCastDiag>();

    /// <summary>
    /// Gives the pawn body back to walk/run while a skill run is still live (#2809). Ends the run as
    /// <see cref="PhaseAwaitResult.Moved"/>, blends out the cast overlay with <paramref name="fadeDuration"/>,
    /// and leaves the cast lease / bar to the server.
    /// </summary>
    public void ReleaseBodyToLocomotion(int objectId, float fadeDuration)
    {
        if (!LocomotionMoveDemandsBody(objectId))
            return;

        if (!_tracks.TryGetHandle(objectId, out EntityHandle entity) ||
            !_tracks.TryGetRun(entity, out RunLease run) ||
            !run.IsLive)
            return;

        BaseAnimationController body = GetRegisteredController(objectId) as BaseAnimationController;
        if (body == null || !body.IsMotionGraphBound)
            return;

        if (!body.IsCastClipActive && body.CastOverlayMixerWeight <= 0.01f)
            return;

        if (_bodyReleaseRunId.TryGetValue(objectId, out long releasingRunId) && releasingRunId == run.RunId)
            return;

        LogReleaseBodyTiming(objectId, run);

        _bodyReleaseRunId[objectId] = run.RunId;
        _tracks.Cancel(entity, PhaseAwaitResult.Moved);
        body.BlendOutCastClip(fadeDuration, CastClipExitReason.Moved);
    }

    /// <summary>Recorded when the runner hands a plan to a new run (diagnostics + stale-move guards).</summary>
    internal void OnSkillRunPlanStarted(RunLease run, SkillExecutionPlan plan)
    {
        if (run == null || plan == null)
            return;

        int objectId = run.Entity.ObjectId;
        _bodyReleaseRunId.Remove(objectId);
        _runCastDiag[objectId] = new RunCastDiag
        {
            RunStartedAt = _clock.Now,
            SkillId = plan.SkillId,
            RunDeadlineAt = run.DeadlineAt,
        };
    }

    void ClearBodyReleaseState(int objectId, long runId)
    {
        if (_bodyReleaseRunId.TryGetValue(objectId, out long releasing) && releasing == runId)
            _bodyReleaseRunId.Remove(objectId);
        if (_runCastDiag.TryGetValue(objectId, out _))
            _runCastDiag.Remove(objectId);
    }

    static bool LocomotionMoveDemandsBody(int objectId)
    {
        IMoveAllCharacters moves = ControllerPacketServices.Moves;
        if (moves != null)
        {
            MovementData data = moves.GetMove(objectId);
            if (data != null && data.IsMove())
                return true;
        }

        if (EntityActionSkill.IsLocalPlayer(objectId) && PlayerStatePacketServices.PlayerState != null)
            return PlayerStatePacketServices.PlayerState.ShouldKeepLocomotion();

        return false;
    }

    void LogReleaseBodyTiming(int objectId, RunLease run)
    {
        if (!_runCastDiag.TryGetValue(objectId, out RunCastDiag diag))
            return;

        float elapsed = _clock.Now - diag.RunStartedAt;
        float deadlineLeft = run.DeadlineAt - _clock.Now;
        MagicGaitTrace.EventId(objectId, "ReleaseBodyToLocomotion",
            "skill=" + diag.SkillId +
            " runElapsed=" + elapsed.ToString("F3") + "s" +
            " runDeadlineLeft=" + deadlineLeft.ToString("F3") + "s" +
            " run=" + run.RunId);
    }
}