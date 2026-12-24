using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class LobbyPawnSkillPreloadEditModeTests
{
    const BindingFlags HiddenStatic = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags ClipInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    [SetUp]
    public void SetUp()
    {
        SkillAnimationDatabase.Initialize();
        ClearLoadedClipsInCache("_raceCacheMFighter");
        Assert.AreEqual(0, CountLoadedClips("_raceCacheMFighter"), "test setup must start with an empty MFighter skill clip cache");
    }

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
    public void World_pawn_with_inactive_entity_parent_keeps_skill_preload()
    {
        var root = new GameObject("world-inactive");
        root.SetActive(false);
        root.AddComponent<UserEntity>();
        var selectableChild = new GameObject("selectable");
        selectableChild.transform.SetParent(root.transform, false);
        selectableChild.AddComponent<SelectableCharacterEntity>();
        try
        {
            Assert.IsTrue(LobbyPawnAnimationPolicy.ShouldPreloadRaceSkillAnimations(selectableChild));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Initialize_skips_LoadRaceAnimations_for_lobby_selectable_pawn()
    {
        var root = new GameObject("lobby-anim");
        root.AddComponent<SelectableCharacterEntity>();
        var animator = root.AddComponent<Animator>();
        AnimatorOverrideController controller = LoadPlayerOverride(CharacterRaceAnimation.MFighter);
        Assert.IsNotNull(controller, "MFighter player overrideController must exist in workspace");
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
        var root = new GameObject("world-anim");
        var entity = root.AddComponent<UserEntity>();
        entity.RaceId = CharacterRaceAnimation.MFighter;
        var animator = root.AddComponent<Animator>();
        AnimatorOverrideController controller = LoadPlayerOverride(CharacterRaceAnimation.MFighter);
        Assert.IsNotNull(controller, "MFighter player overrideController must exist in workspace");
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

    static void ClearLoadedClipsInCache(string cacheFieldName)
    {
        FieldInfo cacheField = typeof(SkillAnimationDatabase).GetField(cacheFieldName, HiddenStatic);
        Assert.IsNotNull(cacheField, "cache field " + cacheFieldName);
        var cache = (Dictionary<string, SkillAnimationDatabase.SkillClips>)cacheField.GetValue(null);
        FieldInfo clipField = typeof(SkillAnimationDatabase.SkillClips).GetField("_clip", ClipInstance);
        Assert.IsNotNull(clipField, "SkillClips._clip");
        foreach (KeyValuePair<string, SkillAnimationDatabase.SkillClips> pair in cache)
            clipField.SetValue(pair.Value, null);
    }

    static int CountLoadedClips(string cacheFieldName)
    {
        FieldInfo field = typeof(SkillAnimationDatabase).GetField(cacheFieldName, HiddenStatic);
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