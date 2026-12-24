using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LobbyPawnLightweightAnimatorEditModeTests
{
    const string PlayerOverrideDir = "Assets/Resources/Data/Animations/Animator/Player/";
    const string PlayerBasicPath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string LobbyBasicPath = "Assets/Resources/Data/Animations/Animator/_Template/Lobby_Basic.controller";
    const string LobbyPlaceholderDir =
        "Assets/Resources/Data/Animations/Animator/_Template/Lobby/WaitPlaceholders/";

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

    static readonly (string prefab, string overrideName)[] WorldCombatPrefabs =
    {
        ("Assets/Resources/Data/Animations/Human/MFighter/User_MFighter.prefab", "MFighter.overrideController"),
        ("Assets/Resources/Data/Animations/Human/MFighter/Player_MFighter.prefab", "MFighter.overrideController"),
        ("Assets/Resources/Data/Animations/Human/FFighter/User_FFighter.prefab", "FFighter.overrideController"),
        ("Assets/Resources/Data/Animations/Human/FFighter/Player_FFighter.prefab", "FFighter.overrideController"),
        ("Assets/Resources/Data/Animations/Human/MMagic/User_MMagic.prefab", "MMagic.overrideController"),
        ("Assets/Resources/Data/Animations/Human/MMagic/Player_MMagic.prefab", "MMagic.overrideController"),
        ("Assets/Resources/Data/Animations/Human/FMagic/User_Fmagic.prefab", "FMagic.overrideController"),
        ("Assets/Resources/Data/Animations/Human/FMagic/Player_FMagic.prefab", "FMagic.overrideController"),
        ("Assets/Resources/Data/Animations/Elf/MElf/User_MElf.prefab", "MElf.overrideController"),
        ("Assets/Resources/Data/Animations/Elf/MElf/Player_MElf.prefab", "MElf.overrideController"),
        ("Assets/Resources/Data/Animations/Elf/FElf/User_FElf.prefab", "FElf.overrideController"),
        ("Assets/Resources/Data/Animations/Elf/FElf/Player_FElf.prefab", "FElf.overrideController"),
        ("Assets/Resources/Data/Animations/DarkElf/MDarkElf/User_MDarkElf.prefab", "MDarkElf.overrideController"),
        ("Assets/Resources/Data/Animations/DarkElf/MDarkElf/Player_MDarkElf.prefab", "MDarkElf.overrideController"),
        ("Assets/Resources/Data/Animations/DarkElf/FDarkElf/User_FDarkElf.prefab", "FDarkElf.overrideController"),
        ("Assets/Resources/Data/Animations/DarkElf/FDarkElf/Player_FDarkElf.prefab", "FDarkElf.overrideController"),
        ("Assets/Resources/Data/Animations/Dwarf/MDwarf/User_MDwarf.prefab", "MDwarf.overrideController"),
        ("Assets/Resources/Data/Animations/Dwarf/MDwarf/Player_MDwarf.prefab", "MDwarf.overrideController"),
        ("Assets/Resources/Data/Animations/Dwarf/FDwarf/User_FDwarf.prefab", "FDwarf.overrideController"),
        ("Assets/Resources/Data/Animations/Dwarf/FDwarf/Player_FDwarf.prefab", "FDwarf.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/MOrc/User_MOrc.prefab", "MOrc.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/MOrc/Player_MOrc.prefab", "MOrc.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/FOrc/User_FOrc.prefab", "FOrc.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/FOrc/Player_FOrc.prefab", "FOrc.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/MShaman/User_MShaman.prefab", "MShaman.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/MShaman/Player_MShaman.prefab", "MShaman.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/FShaman/User_FShaman.prefab", "FShaman.overrideController"),
        ("Assets/Resources/Data/Animations/Orc/FShaman/Player_FShaman.prefab", "FShaman.overrideController"),
    };

    static readonly string[] LobbyWaitWeapons =
    {
        "hand", "1hs", "2hs", "bow", "dual", "pole", "fist",
    };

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

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        AnimTweenTable.Instance.Initialize();
        ItemTable items = new ItemTable();
        items.InitializeTables();
        TablePacketServices.Bind(items: items, animTweens: AnimTweenTable.Instance);
    }

    [Test]
    public void Pawn_prefabs_have_no_transitive_combat_controller_dependencies()
    {
        HashSet<string> forbiddenGuids = LoadGuidsFromDirectory(PlayerOverrideDir, ".overrideController");
        forbiddenGuids.Add(AssetDatabase.AssetPathToGUID(PlayerBasicPath));

        for (int i = 0; i < PawnPrefabPaths.Length; i++)
        {
            string path = PawnPrefabPaths[i];
            string[] deps = AssetDatabase.GetDependencies(path, true);
            for (int d = 0; d < deps.Length; d++)
            {
                string dep = deps[d];
                string guid = AssetDatabase.AssetPathToGUID(dep);
                Assert.IsFalse(
                    forbiddenGuids.Contains(guid),
                    path + " must not depend on combat animator asset " + dep);
            }
        }
    }

    [Test]
    public void Lobby_Basic_depends_only_on_named_wait_placeholder_clips()
    {
        string[] deps = AssetDatabase.GetDependencies(LobbyBasicPath, true);
        for (int i = 0; i < deps.Length; i++)
        {
            string dep = deps[i];
            if (dep.EndsWith(".cs"))
                continue;
            if (dep == LobbyBasicPath)
                continue;
            if (dep.StartsWith(LobbyPlaceholderDir) && dep.EndsWith(".anim"))
                continue;
            Assert.Fail("Lobby_Basic has unexpected dependency " + dep);
        }

        Assert.Less(File.ReadAllLines(LobbyBasicPath).Length, 400, "Lobby_Basic should be a small wait-only controller");
    }

    [Test]
    public void World_user_and_player_prefabs_still_depend_on_combat_override_controllers()
    {
        for (int i = 0; i < WorldCombatPrefabs.Length; i++)
        {
            (string path, string overrideName) = WorldCombatPrefabs[i];
            string expectedOverride = PlayerOverrideDir + overrideName;
            string expectedGuid = AssetDatabase.AssetPathToGUID(expectedOverride);
            Assert.IsFalse(string.IsNullOrEmpty(expectedGuid), expectedOverride + " missing");

            bool found = false;
            string[] deps = AssetDatabase.GetDependencies(path, true);
            for (int d = 0; d < deps.Length; d++)
            {
                if (AssetDatabase.AssetPathToGUID(deps[d]) == expectedGuid)
                {
                    found = true;
                    break;
                }
            }

            Assert.IsTrue(found, path + " must depend on " + expectedOverride);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            var overrideController = controller as AnimatorOverrideController;
            Assert.IsNotNull(overrideController, path + " Animator must use AnimatorOverrideController");
            Assert.Greater(overrideController.overridesCount, 0, path + " combat override must bind clips");
        }
    }

    [Test]
    public void Lobby_wait_resolver_finds_clips_for_all_races_with_AnimTween()
    {
        for (int r = 0; r < PlayerRaces.Length; r++)
        {
            CharacterRaceAnimation race = PlayerRaces[r];
            for (int w = 0; w < LobbyWaitWeapons.Length; w++)
            {
                string weapon = LobbyWaitWeapons[w];
                Assert.IsTrue(
                    LobbyPlayerWaitClipResolver.TryGetResourcesPath(race, weapon, out string path),
                    race + " weapon=" + weapon);
                AnimationClip clip = Resources.Load<AnimationClip>(path);
                Assert.IsNotNull(clip, race + " weapon=" + weapon + " missing clip at " + path);
                Assert.IsFalse(string.IsNullOrEmpty(clip.name), path);
            }
        }
    }

    [Test]
    public void BindWaitLocomotionClip_works_against_Lobby_Basic_template()
    {
        RuntimeAnimatorController template = Resources.Load<RuntimeAnimatorController>(
            "Data/Animations/Animator/_Template/Lobby_Basic");
        Assert.IsNotNull(template);
        var draft = new AnimatorOverrideController(template) { name = "MFighter_test" };
        AnimationClip wait = Resources.Load<AnimationClip>(
            "Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_Hand_MFighter");
        Assert.IsNotNull(wait);
        Assert.DoesNotThrow(() => LobbyPawnAnimatorSetup.BindWaitLocomotionClip(draft, wait, "hand"));
        Object.DestroyImmediate(draft);
    }

    [Test]
    public void Shared_lobby_override_is_reused_and_survives_pawn_destroy()
    {
        var rootA = new GameObject("lobby-a");
        rootA.AddComponent<SelectableCharacterEntity>();
        var animA = new GameObject("anim");
        animA.transform.SetParent(rootA.transform, false);
        animA.AddComponent<Animator>();
        rootA.AddComponent<UserGear>();

        var rootB = new GameObject("lobby-b");
        rootB.AddComponent<SelectableCharacterEntity>();
        var animB = new GameObject("anim");
        animB.transform.SetParent(rootB.transform, false);
        animB.AddComponent<Animator>();
        rootB.AddComponent<UserGear>();

        try
        {
            LobbyPawnAnimatorSetup.PrepareInactivePawn(rootA, CharacterRaceAnimation.MFighter, "hand");
            RuntimeAnimatorController first = animA.GetComponent<Animator>().runtimeAnimatorController;
            Assert.IsNotNull(first);
            Assert.IsTrue(LobbyPawnAnimatorSetup.IsSharedAnimatorController(first));

            LobbyPawnAnimatorSetup.PrepareInactivePawn(rootB, CharacterRaceAnimation.MFighter, "hand");
            RuntimeAnimatorController second = animB.GetComponent<Animator>().runtimeAnimatorController;
            Assert.AreSame(first, second, "same race+weapon should share one override instance");

            Object.DestroyImmediate(rootA);
            Assert.IsTrue(LobbyPawnAnimatorSetup.IsSharedAnimatorController(second));
            Assert.IsNotNull(second, "shared override must survive after one pawn is destroyed");
        }
        finally
        {
            Object.DestroyImmediate(rootB);
            Object.DestroyImmediate(rootA);
        }
    }

    [Test]
    public void Lobby_roster_preload_deduplicates_wait_clips_including_alternate_stem()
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

    static HashSet<string> LoadGuidsFromDirectory(string dir, string extension)
    {
        var guids = new HashSet<string>();
        string[] files = Directory.GetFiles(dir, "*" + extension + ".meta");
        for (int i = 0; i < files.Length; i++)
        {
            string text = File.ReadAllText(files[i]);
            int i0 = text.IndexOf("guid: ", System.StringComparison.Ordinal);
            if (i0 >= 0)
                guids.Add(text.Substring(i0 + 6, 32));
        }

        return guids;
    }
}