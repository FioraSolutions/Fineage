using UnityEngine;

/// <summary>
/// Interlude <c>LineageWarrior.AnimateMoving()</c> / <c>LoopIfNeeded(GetCurMoveAnimName(), …)</c>: start or
/// crossfade locomotion only when the clip being blended in is not already the wanted gait family, or when the
/// animator is stuck on wait/atkwait while the pawn still moves.
/// </summary>
public static class PlayerLocomotionMoveRefresh
{
    /// <summary>
    /// Walk phase of Interlude ground locomotion (12/30 s wind-up when run mode is on). Chase repath keeps run
    /// when <paramref name="keepsRunGait"/> is true.
    /// </summary>
    public static bool ResolveWalkPhase(float moveTimer, bool running, bool keepsRunGait)
    {
        if (running && keepsRunGait)
            return false;
        return L2PlayerMoveGait.IsWalkStart(moveTimer, running, npc: false);
    }

    public static string WantedLocomotionFamily(bool walkPhase) =>
        walkPhase ? PlayerLocomotionPose.WalkFamily : PlayerLocomotionPose.RunFamily;

    /// <summary>
    /// Locomotion family from the clip the Animator is blending toward (next clip during a crossfade).
    /// </summary>
    public static string PlayingLocomotionFamily(Animator animator, int layerIndex = 0)
    {
        string clip = PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, layerIndex);
        return PlayerLocomotionPose.PlayingFamily(clip);
    }

    public static bool IsAnimatorOffLocomotionGait(Animator animator, int layerIndex = 0)
    {
        string family = PlayingLocomotionFamily(animator, layerIndex);
        if (family == null)
            return true;
        return family == PlayerLocomotionPose.WaitFamily || family == PlayerLocomotionPose.AtkWaitFamily;
    }

    /// <summary>
    /// True when <c>LoopIfNeeded</c> would crossfade: wrong locomotion family on the blend-in clip, or off-gait wait.
    /// </summary>
    public static bool NeedsMoveAnimRefresh(Animator animator, string wantedFamily, int layerIndex = 0)
    {
        if (string.IsNullOrEmpty(wantedFamily))
            return false;
        if (IsAnimatorOffLocomotionGait(animator, layerIndex))
            return true;
        string playing = PlayingLocomotionFamily(animator, layerIndex);
        return !string.Equals(playing, wantedFamily, System.StringComparison.Ordinal);
    }

    /// <summary>
    /// LoopIfNeeded parity for the local hero after a move order or retarget. Does not reset <c>moveTimer</c>.
    /// </summary>
    public static void RefreshLocalMoveAnimation(PlayerStateMachine stateMachine)
    {
        if (stateMachine == null)
            return;

        Entity local = DomainPacketServices.LocalPlayer;
        PlayerController mover = ControllerPacketServices.Player;
        bool running = local != null && local.Running;
        float moveTimer = mover != null ? mover.GetMoveTimer() : 0f;
        bool keepsRun = mover != null && mover.KeepsRunGait();
        bool walkPhase = ResolveWalkPhase(moveTimer, running, keepsRun);
        string wantedFamily = WantedLocomotionFamily(walkPhase);

        IAnimationController controller = local != null
            ? PlayerLocomotionPoseSync.ResolveController(local)
            : null;
        Animator animator = controller != null ? controller.GetAnimator() : null;

        string suffix = local != null ? PlayerLocomotionPoseSync.EquipSuffix(local) : null;
        if (!string.IsNullOrEmpty(suffix))
        {
            string stateName = PlayerLocomotionPose.Resolve(suffix, wantedFamily);
            if (!string.IsNullOrEmpty(stateName)
                && PlayerLocomotionCrossFade.IsAlreadyPlaying(controller, stateName)
                && !IsAnimatorOffLocomotionGait(animator))
            {
                local.RefreshLocomotionAnimRates();
                return;
            }
        }

        if (animator != null && !NeedsMoveAnimRefresh(animator, wantedFamily))
        {
            local?.RefreshLocomotionAnimRates();
            return;
        }

        Animation grounded = walkPhase ? AnimationNames.WALK : AnimationNames.RUN;
        Animation play = ForRide(stateMachine, grounded);
        ControllerPacketServices.Animations.PlayAnimation(
            stateMachine.GetObjectId(), play.ToString(), disableTriggerAfterStart: true);
        local?.RefreshLocomotionAnimRates();
    }

    static Animation ForRide(PlayerStateMachine stateMachine, Animation grounded)
    {
        if (stateMachine == null || !stateMachine.Riding || grounded == null)
            return grounded;
        if (grounded.Value.StartsWith("run"))
            return AnimationNames.STRIDER_RUN;
        if (grounded.Value.StartsWith("walk"))
            return AnimationNames.STRIDER_WALK;
        return AnimationNames.STRIDER_WAIT;
    }
}