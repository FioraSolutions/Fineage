using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// #2012 — player locomotion loops use anim-sequences retail clock (<c>frame_count / rate</c>), not hardcoded
/// <c>AnimatorState.m_Speed</c> 0.1/0.3 compensation for 24 fps imports.
/// </summary>
public sealed class PlayerLocomotionCycle2012EditModeTests
{
    const string PlayerBasicPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string PlayerOverrideDir = "Assets/Resources/Data/Animations/Animator/Player/";

    static readonly CharacterRaceAnimation[] AllPlayerRaces =
    {
        CharacterRaceAnimation.MFighter, CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MMagic, CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MElf, CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MDarkElf, CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MOrc, CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman, CharacterRaceAnimation.FShaman,
        CharacterRaceAnimation.MDwarf, CharacterRaceAnimation.FDwarf,
    };

    static readonly string[] LocomotionWeapons =
    {
        "hand", "1HS", "2HS", "bow", "dual", "pole", "fist",
    };

    [OneTimeSetUp]
    public void OneTimeSetUp() => AnimNotifyTable.Load();

    [Test]
    public void Player_Basic_stationary_locomotion_states_use_unity_speed_one_not_hardcoded_compensation()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerBasicPath);
        Assert.IsNotNull(controller, PlayerBasicPath);
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            string name = child.state.name;
            if (!PlayerLocomotionCycleTiming.IsStationaryLocomotionState(name))
                continue;
            Assert.AreEqual(1f, child.state.speed, 0.0001f, name + " m_Speed must be 1 (#2012)");
            Assert.IsFalse(
                Mathf.Approximately(child.state.speed, 0.1f) || Mathf.Approximately(child.state.speed, 0.3f),
                name + " must not use legacy 0.1/0.3 m_Speed hacks");
        }
    }

    [Test]
    public void All_14_races_weapon_locomotion_loops_match_anim_sequences_within_one_official_frame()
    {
        float unityRun = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseRunSpeedUu);
        float unityWalk = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseWalkSpeedUu);

        foreach (CharacterRaceAnimation profile in AllPlayerRaces)
        {
            AnimatorOverrideController ovr = LoadRaceOverride(profile);
            var probe = new GameObject("cycle-" + profile);
            try
            {
                Animator animator = probe.AddComponent<Animator>();
                animator.runtimeAnimatorController = ovr;

                foreach (string weapon in LocomotionWeapons)
                {
                    AssertCycle(profile, animator, PlayerLocomotionPose.WaitFamily, weapon, speedParameter: 1f);
                    AssertCycle(profile, animator, PlayerLocomotionPose.AtkWaitFamily, weapon, speedParameter: 1f);

                    string walkState = PlayerLocomotionPose.Resolve(weapon, PlayerLocomotionPose.WalkFamily);
                    string runState = PlayerLocomotionPose.Resolve(weapon, PlayerLocomotionPose.RunFamily);
                    if (TryClip(animator, walkState, out AnimationClip walkClip))
                        AssertMovingCycle(profile, weapon, walkState, walkClip, unityWalk, LocomotionGait.MinWalkRate);
                    if (TryClip(animator, runState, out AnimationClip runClip))
                        AssertMovingCycle(profile, weapon, runState, runClip, unityRun, LocomotionGait.MinRunRate);
                }

                AssertMfighter2HsReference(profile, animator);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }
    }

    static void AssertMfighter2HsReference(CharacterRaceAnimation profile, Animator animator)
    {
        if (profile != CharacterRaceAnimation.MFighter)
            return;
        string state = PlayerLocomotionPose.Resolve("2HS", PlayerLocomotionPose.WaitFamily);
        Assert.IsTrue(PlayerLocomotionCycleTiming.TryStateAnimatorSpeed(animator, state, out float rate, out float official));
        Assert.AreEqual(10f / 3f, official, 0.02f, "MFighter Wait_2HS retail seconds");
        AssertCycle(profile, animator, PlayerLocomotionPose.WaitFamily, "2HS", speedParameter: 1f, rate, official);
    }

    static void AssertCycle(
        CharacterRaceAnimation profile,
        Animator animator,
        string family,
        string weapon,
        float speedParameter,
        float? expectedRate = null,
        float? expectedOfficial = null)
    {
        string state = PlayerLocomotionPose.Resolve(weapon, family);
        if (!TryClip(animator, state, out AnimationClip clip))
            return;

        Assert.IsTrue(
            PlayerLocomotionCycleTiming.TryStateAnimatorSpeed(animator, state, out float animatorSpeed, out float official),
            profile + " " + state + " missing anim-sequences clock");

        if (expectedOfficial.HasValue)
            Assert.AreEqual(expectedOfficial.Value, official, 0.02f, profile + " " + state);
        if (expectedRate.HasValue)
            Assert.AreEqual(expectedRate.Value, animatorSpeed, 0.02f, profile + " " + state);

        animator.speed = 1f;
        animator.SetFloat(PlayerLocomotionCycleTiming.IdleCycleRateParameter, animatorSpeed);
        float effective = PlayerLocomotionCycleTiming.EffectiveCycleSeconds(
            clip.length, animatorSpeed, 1f, 1f);
        float tolerance = OneOfficialFrameTolerance(clip.name, official);
        Assert.AreEqual(official, effective, tolerance,
            profile + " " + state + " effective=" + effective + " official=" + official + " clipLen=" + clip.length);
    }

    static void AssertMovingCycle(
        CharacterRaceAnimation profile,
        string weapon,
        string state,
        AnimationClip clip,
        float authoredMps,
        float minRate)
    {
        string owner = profile + "_anim";
        Assert.IsTrue(
            PlayerLocomotionCycleTiming.TryOfficialCycleSeconds(clip.name, owner, out float official, out string error),
            profile + " " + state + " " + error);
        float gaitRate = LocomotionGait.PlaybackRateForSequence(
            authoredMps, authoredMps, clip.length, official, minRate, LocomotionGait.MaxRate);
        float effective = PlayerLocomotionCycleTiming.EffectiveCycleSeconds(clip.length, 1f, gaitRate, 1f);
        float tolerance = OneOfficialFrameTolerance(clip.name, official);
        Assert.AreEqual(official, effective, tolerance,
            profile + " " + state + " gaitRate=" + gaitRate);
    }

    static float OneOfficialFrameTolerance(string clipName, float officialSeconds)
    {
        if (!AnimNotifySequenceResolver.TryResolve(
                clipName, PlayerLocomotionCycleTiming.MeshAnimationFromClipName(clipName),
                out string animation, out string sequence, out _)
            || !AnimNotifyTable.TryGetSequenceClock(animation, sequence, out int frames, out float rate)
            || frames <= 0
            || rate <= 0f)
            return Math.Max(0.02f, officialSeconds * 0.05f);
        return 1f / rate;
    }

    static bool TryClip(Animator animator, string stateName, out AnimationClip clip) =>
        PlayerLocomotionCycleTiming.TryFindStateClip(animator, stateName, out clip);

    static AnimatorOverrideController LoadRaceOverride(CharacterRaceAnimation profile)
    {
        string path = PlayerOverrideDir + profile + ".overrideController";
        var ovr = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        Assert.IsNotNull(ovr, path);
        return ovr;
    }
}