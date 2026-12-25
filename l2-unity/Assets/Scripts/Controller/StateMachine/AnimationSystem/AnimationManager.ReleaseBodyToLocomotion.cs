using System.Collections.Generic;
using UnityEngine;

public partial class AnimationManager
{
    struct RunCastDiag
    {
        public long RunId;
        public float RunStartedAt;
        public int SkillId;
        public float RunDeadlineAt;
    }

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

        LogReleaseBodyTiming(objectId, run);
        _tracks.Cancel(entity, PhaseAwaitResult.Moved);

        BaseAnimationController body = GetRegisteredController(objectId) as BaseAnimationController;
        if (body != null && body.IsMotionGraphBound &&
            (body.IsCastClipActive || body.CastOverlayMixerWeight > 0.01f))
        {
            body.BlendOutCastClip(fadeDuration, CastClipExitReason.Moved);
        }
    }

    /// <summary>Recorded when the runner hands a plan to a new run (diagnostics + stale-move guards).</summary>
    internal void OnSkillRunPlanStarted(RunLease run, SkillExecutionPlan plan)
    {
        if (run == null || plan == null)
            return;

        int objectId = run.Entity.ObjectId;
        _runCastDiag[objectId] = new RunCastDiag
        {
            RunId = run.RunId,
            RunStartedAt = _clock.Now,
            SkillId = plan.SkillId,
            RunDeadlineAt = run.DeadlineAt,
        };
    }

    void ClearBodyReleaseState(int objectId, long runId)
    {
        if (_runCastDiag.TryGetValue(objectId, out RunCastDiag diag) && diag.RunId == runId)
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
        if (!_runCastDiag.TryGetValue(objectId, out RunCastDiag diag) || diag.RunId != run.RunId)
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