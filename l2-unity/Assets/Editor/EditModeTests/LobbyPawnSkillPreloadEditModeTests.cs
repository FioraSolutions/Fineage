using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LobbyPawnSkillPreloadEditModeTests
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

    [Test]
    public void Lobby_pawn_policy_skips_skill_preload_for_selectable_without_entity()
    {
        var root = new GameObject("lobby-pawn");
        root.AddComponent<SelectableCharacterEntity>();
        try
        {
            Assert.IsFalse(LobbyPawnAnimationPolicy.ShouldPreloadRaceSkillAnimations(root));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void World_pawn_policy_keeps_skill_preload_without_selectable()
    {
        var root = new GameObject("world-pawn");
        root.AddComponent<NetworkAnimationController>();
        try
        {
            Assert.IsTrue(LobbyPawnAnimationPolicy.ShouldPreloadRaceSkillAnimations(root));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Initialize_skips_LoadRaceAnimations_for_lobby_selectable_pawn()
    {
        SkillAnimationDatabase.Initialize();
        Assume.That(CountLoadedClips("_raceCacheMFighter"), Is.EqualTo(0));

        var root = new GameObject("lobby-anim");
        root.AddComponent<SelectableCharacterEntity>();
        var animator = root.AddComponent<Animator>();
        AnimatorOverrideController controller = LoadPlayerOverride(CharacterRaceAnimation.MFighter);
        Assume.That(controller, Is.Not.Null);
        animator.runtimeAnimatorController = controller;
        root.SetActive(true);
        var network = root.AddComponent<NetworkAnimationController>();

        try
        {
            network.Initialize();
            Assert.AreEqual(0, CountLoadedClips("_raceCacheMFighter"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Initialize_preloads_skill_clips_for_world_user_pawn()
    {
        SkillAnimationDatabase.Initialize();
        Assume.That(CountLoadedClips("_raceCacheMFighter"), Is.EqualTo(0));

        var root = new GameObject("world-anim");
        var entity = root.AddComponent<UserEntity>();
        entity.RaceId = CharacterRaceAnimation.MFighter;
        var animator = root.AddComponent<Animator>();
        AnimatorOverrideController controller = LoadPlayerOverride(CharacterRaceAnimation.MFighter);
        Assume.That(controller, Is.Not.Null);
        animator.runtimeAnimatorController = controller;
        root.SetActive(true);
        var network = root.AddComponent<NetworkAnimationController>();

        try
        {
            network.Initialize();
            Assert.Greater(CountLoadedClips("_raceCacheMFighter"), 0);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static AnimatorOverrideController LoadPlayerOverride(CharacterRaceAnimation profile) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + profile + ".overrideController");

    static int CountLoadedClips(string cacheFieldName)
    {
        FieldInfo field = typeof(SkillAnimationDatabase).GetField(cacheFieldName, Hidden);
        Assert.IsNotNull(field, "cache field " + cacheFieldName);
        var cache = (Dictionary<string, SkillAnimationDatabase.SkillClips>)field.GetValue(null);
        int loaded = 0;
        foreach (KeyValuePair<string, SkillAnimationDatabase.SkillClips> pair in cache)
        {
            if (pair.Value.GetClip() != null)
                loaded++;
        }

        return loaded;
    }
}