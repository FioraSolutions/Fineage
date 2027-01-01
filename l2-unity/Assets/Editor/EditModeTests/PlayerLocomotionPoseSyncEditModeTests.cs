using System;
using System.IO;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Weapon-swap idle stance must re-pose from the clip the Animator is blending toward, not the outgoing stance
/// left on layer 0 during a crossfade. <see cref="PlayerEntity.RefreshVisuals"/> and
/// <see cref="UserEntity.RefreshVisuals"/> call <see cref="PlayerLocomotionPoseSync.SyncFromPlayingClip"/> so gear
/// swaps on a standing pawn correct immediately; <see cref="PlayerLocomotionPoseSync.ClipNameFromAnimator"/> prefers
/// <see cref="Animator.GetNextAnimatorClipInfo"/> while <see cref="Animator.IsInTransition"/> is true.
/// </summary>
public sealed class PlayerLocomotionPoseSyncEditModeTests
{
    const string HandWaitClip = "MFighter_m000_b.ao_wait_Hand_MFighter";
    const string OneHandWaitClip = "MFighter_m000_b.ao_wait_1HS_MFighter";

    sealed class AnimatorOnlyController : IAnimationController
    {
        readonly Animator _animator;

        public AnimatorOnlyController(Animator animator) => _animator = animator;

        public Animator GetAnimator() => _animator;

        public void SetBool(string name, bool value, string entityName = "") { }
        public string GetAnimatorName() => null;
        public void SetInt(string name, int value) { }
        public void ToggleAnimationTrigger(string name) { }
        public void ResetAnimationTrigger(string name) { }
        public void ToggleAnimationCrossFade(string name, float duration = 0.3f) { }
        public void CrossFadeInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void CrossFadeRestartInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void SnapToState(int stateHash, float normalizedTime = 0f) { }
        public float GetEventTimeByName(AnimationClip clip, string eventName) => 0f;
        public bool GetBool(string name) => false;
        public int GetInt(string name) => 0;
        public void SetAnimatorSpeed(float value) { }
        public void SetEnabled(bool value) { }
        public void SetPAtkSpeed(float newAtkSpd) { }

        public event Action<string> OnAnimationFinished { add { } remove { } }
        public event Action<string> OnAnimationStartShoot { add { } remove { } }
        public event Action<string> OnAnimationStartHit { add { } remove { } }
        public event Action<string> OnAnimationFinishedHit { add { } remove { } }
    }

    [Test]
    public void ClipNameFromAnimator_WhenCrossfading_PrefersNextClip()
    {
        AnimationClip clipHand = new AnimationClip { name = HandWaitClip };
        AnimationClip clip1hs = new AnimationClip { name = OneHandWaitClip };

        var controller = new AnimatorController { name = "PoseSyncTransitionTest" };
        var layer = new AnimatorControllerLayer { name = "Base", stateMachine = new AnimatorStateMachine() };
        controller.AddLayer(layer);
        AnimatorStateMachine sm = layer.stateMachine;
        sm.name = "Base";
        AnimatorState stateHand = sm.AddState("wait_hand");
        stateHand.motion = clipHand;
        AnimatorState state1hs = sm.AddState("wait_1hs");
        state1hs.motion = clip1hs;
        sm.defaultState = stateHand;
        var transition = stateHand.AddTransition(state1hs);
        transition.duration = 0.25f;
        transition.hasExitTime = false;

        var go = new GameObject("pose-sync-transition");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.Play(stateHand.nameHash, 0, 0f);
            animator.Update(0f);
            animator.CrossFade(state1hs.nameHash, 0.25f, 0, 0f);
            animator.Update(0.001f);

            Assert.IsTrue(animator.IsInTransition(0), "crossfade must be active for this regression");

            string fromHelper = PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, 0);
            string fromController = PlayerLocomotionPoseSync.CurrentClipName(new AnimatorOnlyController(animator));

            Assert.AreEqual(OneHandWaitClip, fromHelper);
            Assert.AreEqual(OneHandWaitClip, fromController);
            Assert.AreNotEqual(HandWaitClip, fromHelper);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(clipHand);
            UnityEngine.Object.DestroyImmediate(clip1hs);
        }
    }

    [Test]
    public void ClipNameFromAnimator_WhenSettled_ReadsCurrentClip()
    {
        AnimationClip clip1hs = new AnimationClip { name = OneHandWaitClip };
        var controller = new AnimatorController { name = "PoseSyncSettledTest" };
        var layer = new AnimatorControllerLayer { name = "Base", stateMachine = new AnimatorStateMachine() };
        controller.AddLayer(layer);
        AnimatorStateMachine sm = layer.stateMachine;
        AnimatorState state1hs = sm.AddState("wait_1hs");
        state1hs.motion = clip1hs;
        sm.defaultState = state1hs;

        var go = new GameObject("pose-sync-settled");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.Play(state1hs.nameHash, 0, 0f);
            animator.Update(0f);

            Assert.IsFalse(animator.IsInTransition(0));
            Assert.AreEqual(OneHandWaitClip, PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, 0));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(clip1hs);
        }
    }

    [Test]
    public void PlayingWeaponSuffix_ReadsWeaponToken_FromRetailClipNames()
    {
        Assert.AreEqual("Hand", PlayerLocomotionPose.PlayingWeaponSuffix(HandWaitClip, "wait"));
        Assert.AreEqual("1HS", PlayerLocomotionPose.PlayingWeaponSuffix(OneHandWaitClip, "wait"));
        Assert.AreEqual("1HS",
            PlayerLocomotionPose.PlayingWeaponSuffix(
                "MFighter_m000_b.ao_atkwait_1HS_MFighter", PlayerLocomotionPose.AtkWaitFamily));
    }

    [Test]
    public void PlayingWeaponSuffix_ReturnsNull_WhenFamilyDoesNotMatchClip()
    {
        Assert.IsNull(PlayerLocomotionPose.PlayingWeaponSuffix(HandWaitClip, "run"));
        Assert.IsNull(PlayerLocomotionPose.PlayingWeaponSuffix(OneHandWaitClip, null));
    }

    [Test]
    public void StaleWait1HS_WithHandClip_IsNotTreatedAsAlreadyPosed()
    {
        string family = PlayerLocomotionPose.PlayingFamily(HandWaitClip);
        string playingWeapon = PlayerLocomotionPose.PlayingWeaponSuffix(HandWaitClip, family);
        const string equipSuffix = "1HS";

        Assert.AreEqual("wait", family);
        Assert.AreEqual("Hand", playingWeapon);
        Assert.IsFalse(
            string.Equals(playingWeapon, equipSuffix, System.StringComparison.OrdinalIgnoreCase),
            "#2136: state name wait_1HS can match while the clip is still wait_Hand — "
            + "sync must compare weapon suffixes, not animator state names");
    }

    [Test]
    public void SyncFromPlayingClip_UsesPlayingWeaponSuffix_NotIsAlreadyPlaying()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts/Controller/StateMachine/State/Helpers/PlayerLocomotionPoseSync.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("PlayerLocomotionPose.PlayingWeaponSuffix", source);
        Assert.IsFalse(
            source.Contains("IsAlreadyPlaying(controller, locoStateName)"),
            "equip sync must not skip from animator state names alone");
    }

    [Test]
    public void IncomingWait1HS_ResolvesFinalStance_ForEquipSuffix()
    {
        string family = PlayerLocomotionPose.PlayingFamily(OneHandWaitClip);
        Assert.AreEqual("wait", family);
        Assert.AreEqual("wait_1HS", PlayerLocomotionPose.Resolve("1HS", family));
        Assert.AreNotEqual(
            PlayerLocomotionPose.Resolve("1HS", family),
            PlayerLocomotionPose.Resolve("hand", PlayerLocomotionPose.PlayingFamily(HandWaitClip)));
    }

    [Test]
    public void PlayerEntity_RefreshVisuals_SyncsLocomotionPoseAfterGear()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Entity/PlayerEntity.Lifecycle.Helpers.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("PlayerLocomotionPoseSync.SyncFromPlayingClip(this)", source);
    }

    [Test]
    public void UserEntity_RefreshVisuals_SyncsLocomotionPoseAfterGear()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Entity/UserEntity.Lifecycle.Core.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("PlayerLocomotionPoseSync.SyncFromPlayingClip(this)", source);
    }
}