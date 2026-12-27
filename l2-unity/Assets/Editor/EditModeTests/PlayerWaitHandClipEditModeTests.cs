using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// EditMode guard: each race override's <c>wait_hand</c> slot must reference the same Resources clip object as
/// <see cref="PlayerLocomotionBodyCatalog.LoadWaitClip"/> (runtime no longer validates this).
/// </summary>
public sealed class PlayerWaitHandClipEditModeTests
{
    const string PlayerOverrideDir = "Assets/Resources/Data/Animations/Animator/Player/";

    static AnimatorOverrideController LoadRaceOverride(CharacterRaceAnimation profile)
    {
        string path = PlayerOverrideDir + profile + ".overrideController";
        var ovr = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        Assert.IsNotNull(ovr, path);
        return ovr;
    }

    static AnimationClip BoundWaitHandClip(RuntimeAnimatorController controller)
    {
        var go = new GameObject("wait-hand-probe");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            AnimationClip bound = LocomotionGait.FindClip(animator, "wait_hand");
            Assert.IsNotNull(bound, "wait_hand override missing on " + controller.name);
            return bound;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Every_player_body_wait_hand_override_matches_catalog_clip_object()
    {
        int races = 0;
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
        {
            races++;
            AnimationClip expected = PlayerLocomotionBodyCatalog.LoadWaitClip(row.Profile);
            Assert.IsNotNull(expected, row.Profile + " catalog wait_hand Resources clip");

            AnimatorOverrideController ovr = LoadRaceOverride(row.Profile);
            AnimationClip bound = BoundWaitHandClip(ovr);
            Assert.AreSame(expected, bound, row.Profile + " wait_hand must be the catalog clip instance");
        }

        Assert.AreEqual(14, races, "all fourteen Interlude player body profiles");
    }
}