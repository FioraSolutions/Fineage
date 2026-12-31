using System;
using System.IO;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// PR2 for #2972 / #3024: LoopIfNeeded move refresh (blend-in clip), live planar speed for anim rates, gait flip refresh.
/// </summary>
public sealed class PlayerLocomotionMoveRefresh2972EditModeTests
{
    const string RunHandClip = "MFighter_m000_b.ao_run_Hand_MFighter";
    const string WalkHandClip = "MFighter_m000_b.ao_walk_Hand_MFighter";
    const string WaitHandClip = "MFighter_m000_b.ao_wait_Hand_MFighter";

    [Test]
    public void PlayingLocomotionFamily_WhenCrossfading_PrefersBlendInClip()
    {
        AnimationClip clipRun = new AnimationClip { name = RunHandClip };
        AnimationClip clipWalk = new AnimationClip { name = WalkHandClip };

        var controller = new AnimatorController { name = "MoveRefreshTransitionTest" };
        var layer = new AnimatorControllerLayer { name = "Base", stateMachine = new AnimatorStateMachine() };
        controller.AddLayer(layer);
        AnimatorStateMachine sm = layer.stateMachine;
        sm.name = "Base";
        AnimatorState stateRun = sm.AddState("run_hand");
        stateRun.motion = clipRun;
        AnimatorState stateWalk = sm.AddState("walk_hand");
        stateWalk.motion = clipWalk;
        sm.defaultState = stateRun;
        stateRun.AddTransition(stateWalk).duration = 0.2f;

        var go = new GameObject("move-refresh-transition");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.Play(stateRun.nameHash, 0, 0f);
            animator.Update(0f);
            animator.CrossFade(stateWalk.nameHash, 0.2f, 0, 0f);
            animator.Update(0.001f);

            Assert.IsTrue(animator.IsInTransition(0));
            Assert.AreEqual(PlayerLocomotionPose.WalkFamily, PlayerLocomotionMoveRefresh.PlayingLocomotionFamily(animator));
            Assert.IsFalse(PlayerLocomotionMoveRefresh.NeedsMoveAnimRefresh(animator, PlayerLocomotionPose.WalkFamily));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(clipRun);
            UnityEngine.Object.DestroyImmediate(clipWalk);
        }
    }

    [Test]
    public void NeedsMoveAnimRefresh_False_WhenBlendInAlreadyMatchesWantedRunDuringRetarget()
    {
        AnimationClip clipRun = new AnimationClip { name = RunHandClip };
        var controller = new AnimatorController { name = "MoveRefreshRunRetarget" };
        var layer = new AnimatorControllerLayer { name = "Base", stateMachine = new AnimatorStateMachine() };
        controller.AddLayer(layer);
        AnimatorState stateRun = layer.stateMachine.AddState("run_hand");
        stateRun.motion = clipRun;
        layer.stateMachine.defaultState = stateRun;

        var go = new GameObject("run-retarget");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.Play(stateRun.nameHash, 0, 0.35f);
            animator.Update(0f);

            Assert.IsFalse(PlayerLocomotionMoveRefresh.NeedsMoveAnimRefresh(animator, PlayerLocomotionPose.RunFamily));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(clipRun);
        }
    }

    [Test]
    public void NeedsMoveAnimRefresh_True_WhenStuckOnWaitWhileMoving()
    {
        AnimationClip clipWait = new AnimationClip { name = WaitHandClip };
        var controller = new AnimatorController { name = "MoveRefreshOffGait" };
        var layer = new AnimatorControllerLayer { name = "Base", stateMachine = new AnimatorStateMachine() };
        controller.AddLayer(layer);
        AnimatorState stateWait = layer.stateMachine.AddState("wait_hand");
        stateWait.motion = clipWait;
        layer.stateMachine.defaultState = stateWait;

        var go = new GameObject("off-gait");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.Play(stateWait.nameHash, 0, 0f);
            animator.Update(0f);

            Assert.IsTrue(PlayerLocomotionMoveRefresh.IsAnimatorOffLocomotionGait(animator));
            Assert.IsTrue(PlayerLocomotionMoveRefresh.NeedsMoveAnimRefresh(animator, PlayerLocomotionPose.RunFamily));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(clipWait);
        }
    }

    [Test]
    public void ResolveWalkPhase_KeepsRunGait_SkipsWalkWindowOnChaseRepath()
    {
        float earlyInWalkWindow = 0.02f;
        float pastWalk = L2PlayerMoveGait.WalkSeconds + 0.05f;

        Assert.IsFalse(PlayerLocomotionMoveRefresh.ResolveWalkPhase(pastWalk, running: true, keepsRunGait: true));
        Assert.IsFalse(PlayerLocomotionMoveRefresh.ResolveWalkPhase(earlyInWalkWindow, running: true, keepsRunGait: true),
            "chase repath keeps run even inside the 12/30s walk wind-up");
        Assert.IsTrue(PlayerLocomotionMoveRefresh.ResolveWalkPhase(earlyInWalkWindow, running: true, keepsRunGait: false),
            "fresh run click still uses walk phase until the wind-up elapses");
    }

    [Test]
    public void Haste_walk_start_anim_rate_uses_live_planar_speed_not_template_walk_stat()
    {
        PlayerLocomotionPlayback.Subject subject = PlayerLocomotionPlayback.Subject.FromProfile(CharacterRaceAnimation.MFighter);
        float authoredWalkMps = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseWalkSpeedUu);
        float hastedWalkMps = NumberUtils.ScaleToUnity(100);
        float templateWalkMps = NumberUtils.ScaleToUnity(80);

        float hastedRate = PlayerLocomotionPlayback.ResolveWalkRate(
            subject, null, "walk_hand", hastedWalkMps, authoredWalkMps);
        float templateRate = PlayerLocomotionPlayback.ResolveWalkRate(
            subject, null, "walk_hand", templateWalkMps, authoredWalkMps);

        Assert.Greater(hastedRate, templateRate);
        Assert.AreEqual(hastedWalkMps / templateWalkMps, hastedRate / templateRate, 0.05f,
            "walk playback must scale with actual planar speed under haste, not unbuffed template walk");
    }

    [Test]
    public void Zero_planar_speed_does_not_produce_NaN_in_sequence_playback_rate()
    {
        float authored = NumberUtils.ScaleToUnity(120f);
        float rate = LocomotionGait.PlaybackRateForSequence(
            currentMetersPerSecond: 0f,
            authoredMetersPerSecond: authored,
            unityClipLength: 1f,
            officialCycleSeconds: 1f,
            LocomotionGait.MinWalkRate,
            LocomotionGait.MaxRate);
        Assert.IsFalse(float.IsNaN(rate));
        Assert.IsFalse(float.IsInfinity(rate));
        Assert.GreaterOrEqual(rate, LocomotionGait.MinWalkRate);
    }

    [Test]
    public void StartAnimMoveTo_wires_LoopIfNeeded_refresh_not_unconditional_NotifyEvent()
    {
        string moveTo = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Controller/StateMachine/Intention/NewIntention/NewMoveToIntention.Core.cs"));
        string movePawn = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Controller/StateMachine/Intention/NewIntention/NewMoveToPawnIntention.Helpers.cs"));

        StringAssert.Contains("PlayerLocomotionMoveRefresh.RefreshLocalMoveAnimation", moveTo);
        StringAssert.Contains("PlayerLocomotionMoveRefresh.RefreshLocalMoveAnimation", movePawn);
        Assert.IsFalse(moveTo.Contains("NotifyEvent(Event.MOVE_TO)"), "local move refresh must not always re-fire MOVE_TO");
        Assert.IsFalse(movePawn.Contains("NotifyEvent(Event.MOVE_TO)"));
    }

    [Test]
    public void Entity_TryResolveSpeeds_uses_live_planar_override_on_player_and_user()
    {
        string player = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Game/Entity/PlayerEntity.Locomotion.Speed.cs"));
        string user = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Game/Entity/UserEntity.Locomotion.Speed.cs"));

        StringAssert.Contains("GetLiveMoveSpeed()", player);
        StringAssert.Contains("movement.GetSpeed()", user);
    }

    [Test]
    public void SwitchWalkToRun_refreshes_anim_rates_on_gait_phase_flip()
    {
        string source = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Controller/PlayerController.Move.Core.cs"));
        StringAssert.Contains("RefreshLocomotionAnimRates()", source);
        StringAssert.Contains("PlayerLocomotionMoveRefresh.RefreshLocalMoveAnimation", source);
    }
}