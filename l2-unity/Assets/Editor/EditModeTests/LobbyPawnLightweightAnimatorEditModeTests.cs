using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LobbyPawnLightweightAnimatorEditModeTests
{
    const string PlayerOverrideDir = "Assets/Resources/Data/Animations/Animator/Player/";
    const string PlayerBasicPath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";

    static readonly string[] PawnPrefabPaths =
    {
        "Assets/Resources/Data/Animations/Human/MFighter/Pawn_MFighter.prefab",
        "Assets/Resources/Data/Animations/Human/FFighter/Pawn_FFighter.prefab",
        "Assets/Resources/Data/Animations/Human/MMagic/Pawn_MMagic.prefab",
        "Assets/Resources/Data/Animations/Human/FMagic/Pawn_FMagic.prefab",
        "Assets/Resources/Data/Animations/Elf/MElf/Pawn_MElf.prefab",
        "Assets/Resources/Data/Animations/Elf/FElf/Pawn_FElf.prefab",
        "Assets/Resources/Data/Animations/DarkElf/MDarkElf/Pawn_MDarkElf.prefab",
        "Assets/Resources/Data/Animations/DarkElf/FDarkElf/Pawn_FDarkElf.prefab",
        "Assets/Resources/Data/Animations/Dwarf/MDwarf/Pawn_MDwarf.prefab",
        "Assets/Resources/Data/Animations/Dwarf/FDwarf/Pawn_FDwarf.prefab",
        "Assets/Resources/Data/Animations/Orc/MOrc/Pawn_MOrc.prefab",
        "Assets/Resources/Data/Animations/Orc/FOrc/Pawn_FOrc.prefab",
        "Assets/Resources/Data/Animations/Orc/MShaman/Pawn_MShaman.prefab",
        "Assets/Resources/Data/Animations/Orc/FShaman/Pawn_FShaman.prefab",
    };

    static readonly string[] WorldUserPrefabPaths =
    {
        "Assets/Resources/Data/Animations/Human/MFighter/User_MFighter.prefab",
        "Assets/Resources/Data/Animations/Human/FFighter/User_FFighter.prefab",
        "Assets/Resources/Data/Animations/Human/MMagic/User_MMagic.prefab",
        "Assets/Resources/Data/Animations/Human/FMagic/User_Fmagic.prefab",
        "Assets/Resources/Data/Animations/Elf/MElf/User_MElf.prefab",
        "Assets/Resources/Data/Animations/Elf/FElf/User_FElf.prefab",
        "Assets/Resources/Data/Animations/DarkElf/MDarkElf/User_MDarkElf.prefab",
        "Assets/Resources/Data/Animations/DarkElf/FDarkElf/User_FDarkElf.prefab",
        "Assets/Resources/Data/Animations/Dwarf/MDwarf/User_MDwarf.prefab",
        "Assets/Resources/Data/Animations/Dwarf/FDwarf/User_FDwarf.prefab",
        "Assets/Resources/Data/Animations/Orc/MOrc/User_MOrc.prefab",
        "Assets/Resources/Data/Animations/Orc/FOrc/User_FOrc.prefab",
        "Assets/Resources/Data/Animations/Orc/MShaman/User_MShaman.prefab",
        "Assets/Resources/Data/Animations/Orc/FShaman/User_FShaman.prefab",
    };

    [TearDown]
    public void TearDown() => LobbyPawnAnimatorSetup.ClearSharedOverridesForTests();

    [Test]
    public void Pawn_prefabs_do_not_reference_combat_override_controllers()
    {
        HashSet<string> overrideGuids = LoadPlayerOverrideGuids();
        string basicGuid = AssetDatabase.AssetPathToGUID(PlayerBasicPath);
        for (int i = 0; i < PawnPrefabPaths.Length; i++)
        {
            string path = PawnPrefabPaths[i];
            string yaml = File.ReadAllText(path);
            foreach (string guid in overrideGuids)
            {
                Assert.IsFalse(
                    yaml.Contains(guid),
                    path + " still references combat override guid " + guid);
            }

            if (!string.IsNullOrEmpty(basicGuid))
            {
                Assert.IsFalse(
                    yaml.Contains(basicGuid),
                    path + " must not embed Player_Basic on the lobby pawn prefab graph");
            }
        }
    }

    [Test]
    public void World_user_prefabs_still_bind_combat_override_controllers()
    {
        for (int i = 0; i < WorldUserPrefabPaths.Length; i++)
        {
            string path = WorldUserPrefabPaths[i];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator, path + " missing Animator");
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            Assert.IsNotNull(controller, path + " missing runtimeAnimatorController on nested anim rig");
            var overrideController = controller as AnimatorOverrideController;
            Assert.IsNotNull(overrideController, path + " expected AnimatorOverrideController, got " + controller.GetType().Name);
            Assert.Greater(overrideController.overridesCount, 0, path + " combat override has no clip bindings");
        }
    }

    static readonly CharacterRaceAnimation[] PlayerRaces =
    {
        CharacterRaceAnimation.MFighter, CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MMagic, CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MElf, CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MDarkElf, CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MDwarf, CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MOrc, CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman, CharacterRaceAnimation.FShaman,
    };

    [Test]
    public void Lobby_wait_resolver_finds_clips_for_all_races_and_weapon_tokens()
    {
        for (int r = 0; r < PlayerRaces.Length; r++)
        {
            CharacterRaceAnimation race = PlayerRaces[r];
            for (int w = 0; w < LobbyPlayerWaitClipResolver.LobbyWeaponTokensForTests.Length; w++)
            {
                string weapon = LobbyPlayerWaitClipResolver.LobbyWeaponTokensForTests[w];
                Assert.IsTrue(
                    LobbyPlayerWaitClipResolver.TryGetResourcesPath(race, weapon, out string path),
                    race + " weapon=" + weapon + " has no wait clip path");
                var clip = Resources.Load<AnimationClip>(path);
                Assert.IsNotNull(clip, race + " weapon=" + weapon + " missing Resources clip at " + path);
            }
        }
    }

    [Test]
    public void Lobby_roster_preload_deduplicates_wait_clips()
    {
        var roster = new List<LobbyCharacter>
        {
            new LobbyCharacter { Id = 0, Slot = 0, Race = (int)CharacterRace.Human, Sex = 0, ClassId = 0 },
            new LobbyCharacter { Id = 1, Slot = 1, Race = (int)CharacterRace.Human, Sex = 0, ClassId = 0 },
        };
        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.Collect(roster);
        Assert.Greater(plan.LobbyWaitClipResourcePaths.Count, 0);
        List<LobbyRosterPreloadScheduler.ResourceLoadEntry> queue =
            LobbyRosterPreloadScheduler.BuildDeduplicatedLoadQueue(plan);
        int waitLoads = 0;
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i].LoadKind == LobbyRosterPreloadScheduler.ResourceLoadKind.AnimationClip)
                waitLoads++;
        }

        Assert.AreEqual(1, waitLoads, "duplicate roster races should dedupe lobby wait clip preloads");
    }

    [Test]
    public void Lobby_pawn_animator_setup_does_not_leak_disposable_runtime_overrides()
    {
        var root = new GameObject("lobby-leak-test");
        root.AddComponent<SelectableCharacterEntity>();
        var animatorGo = new GameObject("anim");
        animatorGo.transform.SetParent(root.transform, false);
        animatorGo.AddComponent<Animator>();
        try
        {
            LobbyPawnAnimatorSetup.PrepareInactivePawn(root, CharacterRaceAnimation.MFighter, "hand");
            Object.DestroyImmediate(root);
            LobbyPawnAnimatorSetup.ClearSharedOverridesForTests();
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);
        }
    }

    static HashSet<string> LoadPlayerOverrideGuids()
    {
        var guids = new HashSet<string>();
        string[] files = Directory.GetFiles(PlayerOverrideDir, "*.overrideController.meta");
        for (int i = 0; i < files.Length; i++)
        {
            string line = File.ReadAllText(files[i]);
            int i0 = line.IndexOf("guid: ", System.StringComparison.Ordinal);
            if (i0 < 0)
                continue;
            guids.Add(line.Substring(i0 + 6, 32));
        }

        return guids;
    }
}