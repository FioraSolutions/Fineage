using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// #3024 — locomotion playback channels stay orthogonal: root Animator.speed stays at gesture rate during
/// crossfades; wait/atkwait retail cycle uses the <c>speed</c> float on the state, not root speed.
/// </summary>
public sealed class PlayerLocomotionAnimTiming3024EditModeTests
{
    const string PlayerBasicPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string LobbyBasicPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Lobby_Basic.controller";

    [OneTimeSetUp]
    public void OneTimeSetUp() => AnimNotifyTable.Load();

    [Test]
    public void Wait_and_atkwait_states_bind_state_speed_to_idle_cycle_float_not_root()
    {
        AssertStationaryStatesUseSpeedParameter(PlayerBasicPath);
        AssertStationaryStatesUseSpeedParameter(LobbyBasicPath);
    }

    [Test]
    public void Stationary_cycle_rate_does_not_write_root_animator_speed()
    {
        var probe = new GameObject("idle-cycle-probe");
        try
        {
            var body = probe.AddComponent<BaseAnimationController>();
            Animator animator = probe.AddComponent<Animator>();
            animator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                    "Assets/Resources/Data/Animations/Animator/Player/MFighter.overrideController");
            animator.speed = AnimPlayback.GestureRate;

            string state = PlayerLocomotionPose.Resolve("hand", PlayerLocomotionPose.WaitFamily);
            Assert.IsTrue(PlayerLocomotionCycleTiming.TryRefreshIdleCycleRate(animator, state),
                "MFighter wait_hand must resolve anim-sequences clock");

            Assert.AreEqual(AnimPlayback.GestureRate, animator.speed, 0.0001f,
                "idle cycle refresh must not scale root Animator.speed (#3024)");
            Assert.Greater(animator.GetFloat(PlayerLocomotionCycleTiming.IdleCycleRateParameter), 0.05f);
        }
        finally
        {
            Object.DestroyImmediate(probe);
        }
    }

    [Test]
    public void Locomotion_crossfade_restores_root_speed_before_blend()
    {
        var probe = new GameObject("crossfade-root");
        try
        {
            probe.AddComponent<BaseAnimationController>();
            Animator animator = probe.AddComponent<Animator>();
            animator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerBasicPath);
            AnimPlayback.SetAnimatorSpeed(animator, 1.85f);

            bool played = PlayerLocomotionCrossFade.TryPlay(
                probe.GetComponent<BaseAnimationController>(),
                PlayerLocomotionPose.Resolve("hand", PlayerLocomotionPose.WalkFamily));
            Assert.IsTrue(played);
            Assert.AreEqual(AnimPlayback.GestureRate, animator.speed, 0.0001f);
        }
        finally
        {
            Object.DestroyImmediate(probe);
        }
    }

    static void AssertStationaryStatesUseSpeedParameter(string controllerPath)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        Assert.IsNotNull(controller, controllerPath);
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            string name = child.state.name;
            if (!PlayerLocomotionCycleTiming.IsStationaryLocomotionState(name))
                continue;
            Assert.IsTrue(child.state.speedParameterActive, name + " must drive m_Speed from a float (#3024)");
            Assert.AreEqual(
                PlayerLocomotionCycleTiming.IdleCycleRateParameter,
                child.state.speedParameter,
                name + " speed parameter");
        }
    }
}