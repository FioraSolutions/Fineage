using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// death / rebirth / sit / stand of Player_Basic must be bound in EVERY race override. An unbound slot silently
/// plays the template clip (another race's body), so one race/sex dies or resurrects with the wrong motion.
public sealed class PlayerLifecycleOverrideBindingEditModeTests
{
    const string TemplatePath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string OverrideDir = "Assets/Resources/Data/Animations/Animator/Player";
    static readonly string[] States = { "death", "rebirth", "sit", "stand" };

    [Test]
    public void Every_race_binds_death_rebirth_sit_stand_to_its_own_body()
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

            foreach (ChildAnimatorState child in template.layers[0].stateMachine.states)
            {
                if (Array.IndexOf(States, child.state.name.ToLowerInvariant()) < 0)
                    continue;
                var original = child.state.motion as AnimationClip;
                if (original == null)
                    continue;
                AnimationClip bound = overrideController[original];
                string have = bound != null ? bound.name : "nothing";
                string want = ".ao_" + child.state.name + "_" + race;
                if (bound == null || have.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0)
                    wrong.Add(race + ": state '" + child.state.name + "' bound to '" + have + "' (" + path
                        + "), expected a clip ending " + want);
            }
        }

        Assert.IsEmpty(wrong, string.Join("\n", wrong));
    }
}
