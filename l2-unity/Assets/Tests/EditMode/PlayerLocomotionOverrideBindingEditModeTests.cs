using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// Every race override of Player_Basic must bind a locomotion state to that race's clip of the SAME sequence
/// (state wait_1HS -> ao_wait_1HS_<Race>), like the original Pawn.GetWaitAnimName()[CurWeaponType].
/// A state bound to another weapon's take makes the pawn hold the wrong stance in the lobby and in the world.
public sealed class PlayerLocomotionOverrideBindingEditModeTests
{
    const string TemplatePath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string OverrideDir = "Assets/Resources/Data/Animations/Animator/Player";
    static readonly string[] Families = { "wait", "atkwait", "walk", "run" };

    [Test]
    public void Every_race_binds_each_locomotion_state_to_its_own_sequence()
    {
        var template = AssetDatabase.LoadAssetAtPath<AnimatorController>(TemplatePath);
        Assert.IsNotNull(template, "missing template controller " + TemplatePath);

        string[] guids = AssetDatabase.FindAssets("t:AnimatorOverrideController", new[] { OverrideDir });
        Assert.GreaterOrEqual(guids.Length, 14, "expected 14 player race overrides under " + OverrideDir);

        var wrong = new List<string>();
        for (int g = 0; g < guids.Length; g++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[g]);
            var overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            string race = System.IO.Path.GetFileNameWithoutExtension(path);

            foreach (AnimatorState state in LocomotionStates(template))
            {
                AnimationClip original = state.motion as AnimationClip;
                if (original == null)
                    continue;
                AnimationClip bound = overrideController[original];
                string want = state.name.ToLowerInvariant();
                string have = bound != null ? bound.name.ToLowerInvariant() : "nothing";
                if (bound == null || !have.EndsWith(".ao_" + want + "_" + race.ToLowerInvariant(), StringComparison.Ordinal))
                    wrong.Add(race + ": state '" + state.name + "' bound to '" + (bound != null ? bound.name : "nothing")
                        + "' (" + path + ") instead of sequence '" + want + "'");
            }
        }

        Assert.IsEmpty(wrong, string.Join("\n", wrong));
    }

    static IEnumerable<AnimatorState> LocomotionStates(AnimatorController controller)
    {
        foreach (AnimatorControllerLayer layer in controller.layers)
        {
            foreach (ChildAnimatorState child in layer.stateMachine.states)
            {
                string name = child.state.name;
                int cut = name.IndexOf('_');
                if (cut <= 0)
                    continue;
                if (Array.IndexOf(Families, name.Substring(0, cut).ToLowerInvariant()) >= 0)
                    yield return child.state;
            }
        }
    }
}
