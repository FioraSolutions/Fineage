using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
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

    static readonly string[] LobbyWaitStateNames =
    {
        "wait_hand", "wait_1HS", "wait_2HS", "wait_bow", "wait_dual", "wait_pole", "wait_fist",
    };

    static readonly string[] LobbyWalkStateNames =
    {
        "walk_hand", "walk_1HS", "walk_2HS", "walk_bow", "walk_dual", "walk_pole", "walk_fist",
    };

    /// <summary>
    /// Retail Interlude AnimTween resolves distinct takes per weapon; empty unless catalogued with reason.
    /// </summary>
    static readonly (CharacterRaceAnimation race, string gait, string weapon)[] HandClipPathAllowlist =
    {
    };

    static ItemTable s_items;
    static AnimTweenTable s_animTweens;
    static ItemTable s_savedItems;
    static AnimTweenTable s_savedAnimTweens;
    static WeapongrpTable s_savedWeaponGrps;
    static ItemNameTable s_savedItemNames;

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
        s_savedItems = TablePacketServices.Items;
        s_savedAnimTweens = TablePacketServices.AnimTweens;
        s_savedWeaponGrps = TablePacketServices.WeaponGrps;
        s_savedItemNames = TablePacketServices.ItemNames;
        s_animTweens = AnimTweenTable.Instance;
        s_animTweens.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        WeapongrpTable weaponGrps = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsNotNull(weaponGrps, "Weapongrp_interlude.txt must load for lobby weapon token tests");
        s_items = new ItemTable();
        s_items.Initialize();
        TablePacketServices.Bind(
            items: s_items,
            animTweens: s_animTweens,
            itemNames: itemNames,
            weaponGrps: weaponGrps);
        // ItemTable.Initialize() only registers the table; weapon rows are built in CacheItems()
        // after WeaponGrps load (same order as TableInitializer.BuildAccountLobbyChunks).
        s_items.CacheItems();
        Assert.IsNotNull(s_items.GetWeapon(1), "Interlude item id 1 (Short Sword) must resolve after lobby table init");
        LineageWarriorAnimAlias.EnsureLoaded();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        WeapongrpTable.UnloadForEditModeTests();
        TablePacketServices.Bind(
            items: s_savedItems,
            animTweens: s_savedAnimTweens,
            weaponGrps: s_savedWeaponGrps,
            itemNames: s_savedItemNames);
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
    public void Lobby_Basic_depends_only_on_named_lobby_placeholder_clips()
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

        Assert.Less(File.ReadAllLines(LobbyBasicPath).Length, 800, "Lobby_Basic should stay a small wait+walk controller");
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
    public void Lobby_Basic_wait_state_speeds_match_Player_Basic()
    {
        AssertLobbyLocomotionSpeedsMatchPlayerBasic(LobbyWaitStateNames, "wait_hand", 0.1f);
    }

    [Test]
    public void Lobby_Basic_walk_state_speeds_match_Player_Basic()
    {
        AssertLobbyLocomotionSpeedsMatchPlayerBasic(LobbyWalkStateNames, "walk_hand", 1f);
    }

    [Test]
    public void Lobby_Basic_walk_speed_parameter_default_matches_Player_Basic()
    {
        AnimatorController player = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerBasicPath);
        AnimatorController lobby = AssetDatabase.LoadAssetAtPath<AnimatorController>(LobbyBasicPath);
        Assert.IsNotNull(player);
        Assert.IsNotNull(lobby);
        Assert.AreEqual(
            FindFloatParameter(player, "walk_speed").defaultFloat,
            FindFloatParameter(lobby, "walk_speed").defaultFloat,
            0.0001f,
            "walk_speed default");
        Assert.Greater(FindFloatParameter(lobby, "walk_speed").defaultFloat, 0f, "walk_speed must not default to 0");
    }

    static void AssertLobbyLocomotionSpeedsMatchPlayerBasic(
        string[] stateNames,
        string syntheticFallback,
        float syntheticSpeed)
    {
        AnimatorController player = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerBasicPath);
        AnimatorController lobby = AssetDatabase.LoadAssetAtPath<AnimatorController>(LobbyBasicPath);
        Assert.IsNotNull(player);
        Assert.IsNotNull(lobby);
        ChildAnimatorState[] playerStates = player.layers[0].stateMachine.states;
        ChildAnimatorState[] lobbyStates = lobby.layers[0].stateMachine.states;
        for (int i = 0; i < stateNames.Length; i++)
        {
            string name = stateNames[i];
            AnimatorState lobbyState = FindState(lobbyStates, name);
            Assert.IsNotNull(lobbyState, "Lobby_Basic missing state " + name);
            AnimatorState playerState = FindState(playerStates, name);
            if (playerState != null)
                Assert.AreEqual(playerState.speed, lobbyState.speed, 0.0001f, name + " m_Speed");
            else
                Assert.AreEqual(syntheticSpeed, lobbyState.speed, 0.0001f, name + " m_Speed (synthetic from " + syntheticFallback + ")");
        }
    }

    [Test]
    public void Lobby_wait_resolver_finds_clips_for_all_races_with_AnimTween()
    {
        AssertLobbyLocomotionResolverFindsClips(PlayerLocomotionPose.WaitFamily, LobbyPlayerWaitClipResolver.TryGetResourcesPath);
    }

    [Test]
    public void Lobby_walk_resolver_finds_clips_for_all_races_with_AnimTween()
    {
        AssertLobbyLocomotionResolverFindsClips(
            PlayerLocomotionPose.WalkFamily,
            (CharacterRaceAnimation race, string weapon, out string path) =>
                LobbyPlayerWaitClipResolver.TryGetResourcesPath(race, weapon, PlayerLocomotionPose.WalkFamily, out path));
    }

    delegate bool TryPathDelegate(CharacterRaceAnimation race, string weapon, out string path);

    static void AssertLobbyLocomotionResolverFindsClips(string gait, TryPathDelegate tryPath)
    {
        for (int r = 0; r < PlayerRaces.Length; r++)
        {
            CharacterRaceAnimation race = PlayerRaces[r];
            Assert.IsTrue(
                tryPath(race, "hand", out string handPath),
                race + " gait=" + gait + " weapon=hand");
            for (int w = 0; w < LobbyWaitWeapons.Length; w++)
            {
                string weapon = LobbyWaitWeapons[w];
                Assert.IsTrue(tryPath(race, weapon, out string path), race + " gait=" + gait + " weapon=" + weapon);
                AnimationClip clip = Resources.Load<AnimationClip>(path);
                Assert.IsNotNull(clip, race + " gait=" + gait + " weapon=" + weapon + " missing clip at " + path);
                Assert.IsFalse(string.IsNullOrEmpty(clip.name), path);
                if (weapon != "hand" && weapon != "fist")
                {
                    if (IsHandClipPathAllowed(race, gait, weapon))
                        continue;
                    Assert.AreNotEqual(
                        handPath,
                        path,
                        race + " " + gait + " " + weapon + " fell back to hand Resources path");
                }
            }
        }
    }

    static bool IsHandClipPathAllowed(CharacterRaceAnimation race, string gait, string weapon)
    {
        for (int i = 0; i < HandClipPathAllowlist.Length; i++)
        {
            (CharacterRaceAnimation allowedRace, string allowedGait, string allowedWeapon) = HandClipPathAllowlist[i];
            if (allowedRace == race
                && string.Equals(allowedGait, gait, System.StringComparison.Ordinal)
                && string.Equals(allowedWeapon, weapon, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static AnimatorControllerParameter FindFloatParameter(AnimatorController controller, string name)
    {
        for (int i = 0; i < controller.parameters.Length; i++)
        {
            AnimatorControllerParameter p = controller.parameters[i];
            if (p.name == name && p.type == AnimatorControllerParameterType.Float)
                return p;
        }

        Assert.Fail(controller.name + " missing float parameter " + name);
        return default;
    }

    [Test]
    public void BuildSharedOverride_binds_wait_hand_for_default_state_when_weapon_is_1HS()
    {
        GameObject instance = CreateLobbyPawnInstance(CharacterRaceAnimation.MFighter);
        try
        {
            LobbyPawnAnimatorSetup.PrepareInactivePawn(instance, CharacterRaceAnimation.MFighter, "1HS");
            var ovr = instance.GetComponentInChildren<Animator>(true).runtimeAnimatorController
                as AnimatorOverrideController;
            Assert.IsNotNull(ovr);

            AnimationClip wait1Hs = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, "1HS");
            Assert.IsNotNull(wait1Hs);
            AssertOverrideClip(ovr, "wait_hand", wait1Hs);
            AssertOverrideClip(ovr, "wait_1HS", wait1Hs);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static GameObject CreateLobbyPawnInstance(CharacterRaceAnimation race)
    {
        string prefabPath = "Assets/Resources/Data/Animations/Human/" + race + "/Pawn_" + race + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        GameObject instance = Object.Instantiate(prefab);
        instance.SetActive(false);
        instance.AddComponent<SelectableCharacterEntity>();
        UserGear gear = instance.GetComponent<UserGear>();
        Assert.IsNotNull(gear);
        gear.Initialize(0, race);
        return instance;
    }

    static void AssertOverrideClip(AnimatorOverrideController ovr, string templateStateName, AnimationClip expected)
    {
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(ovr.overridesCount);
        ovr.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key != null
                && string.Equals(pairs[i].Key.name, templateStateName, System.StringComparison.OrdinalIgnoreCase))
            {
                Assert.AreSame(expected, pairs[i].Value, templateStateName + " override");
                return;
            }
        }

        Assert.Fail("override missing slot " + templateStateName);
    }

    [Test]
    public void PrepareInactivePawn_binds_wait_and_walk_clips_against_Lobby_Basic_template()
    {
        GameObject pawn = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Human/MFighter/Pawn_MFighter.prefab");
        Assert.IsNotNull(pawn);
        GameObject instance = Object.Instantiate(pawn);
        instance.SetActive(false);
        instance.AddComponent<SelectableCharacterEntity>();
        try
        {
            UserGear gear = instance.GetComponent<UserGear>();
            Assert.IsNotNull(gear);
            gear.Initialize(0, CharacterRaceAnimation.MFighter);
            LobbyPawnAnimatorSetup.PrepareInactivePawn(instance, CharacterRaceAnimation.MFighter, "hand");
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            var ovr = animator.runtimeAnimatorController as AnimatorOverrideController;
            Assert.IsNotNull(ovr);
            Assert.Greater(ovr.overridesCount, 0);
            AssertOverrideBound(ovr, PlayerLocomotionPose.WaitFamily, "hand");
            AssertOverrideBound(ovr, PlayerLocomotionPose.WalkFamily, "hand");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static void AssertOverrideBound(AnimatorOverrideController ovr, string locomotionFamily, string weaponToken)
    {
        string wantedState = PlayerLocomotionPose.Resolve(weaponToken, locomotionFamily);
        AnimationClip waitClip = locomotionFamily == PlayerLocomotionPose.WalkFamily
            ? LobbyPlayerWaitClipResolver.LoadWalk(CharacterRaceAnimation.MFighter, weaponToken)
            : LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, weaponToken);
        Assert.IsNotNull(waitClip, locomotionFamily);
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(ovr.overridesCount);
        ovr.GetOverrides(pairs);
        bool found = false;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key != null
                && string.Equals(pairs[i].Key.name, wantedState, System.StringComparison.OrdinalIgnoreCase))
            {
                Assert.AreSame(waitClip, pairs[i].Value, wantedState + " override");
                found = true;
                break;
            }
        }

        Assert.IsTrue(found, "override missing slot " + wantedState);
    }

    [Test]
    public void LineageWarrior_weapon_tokens_resolve_non_hand_wait_paths()
    {
        WeapongrpTable grpTable = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsNotNull(grpTable);
        Assert.IsTrue(
            LobbyPlayerWaitClipResolver.TryGetResourcesPath(
                CharacterRaceAnimation.MFighter,
                "hand",
                out string handPath));
        foreach ((int handness, string token) in new (int, string)[]
        {
            (1, "1HS"), (2, "2HS"), (3, "dual"), (4, "pole"), (5, "bow"),
        })
        {
            int itemId = FirstWeaponWithHandness(grpTable, handness);
            string resolvedToken = LineageWarriorBodyWeapon.BodyToken(
                "MFighter",
                itemId,
                grpTable.WeaponGrps[itemId]);
            Assert.AreEqual(token, resolvedToken);
            var appearance = new PlayerAppearance { RHand = itemId };
            string viaPaperdoll = LobbyPawnPresentation.ResolveWeaponTokenFromPaperdoll(
                CharacterRaceAnimation.MFighter,
                appearance,
                s_items);
            Assert.AreEqual(resolvedToken, viaPaperdoll);
            Assert.IsTrue(
                LobbyPlayerWaitClipResolver.TryGetResourcesPath(
                    CharacterRaceAnimation.MFighter,
                    viaPaperdoll,
                    out string clipPath),
                "token=" + viaPaperdoll);
            Assert.AreNotEqual(handPath, clipPath, "token " + viaPaperdoll + " must not fall back to hand wait clip");
        }

        Assert.IsTrue(
            LobbyPlayerWaitClipResolver.TryGetResourcesPath(
                CharacterRaceAnimation.MFighter,
                "fist",
                out string fistPath));
        Assert.AreNotEqual(handPath, fistPath);
    }

    [Test]
    public void Shared_lobby_override_is_reused_and_survives_pawn_destroy()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Human/MFighter/Pawn_MFighter.prefab");
        GameObject rootA = Object.Instantiate(prefab);
        GameObject rootB = Object.Instantiate(prefab);
        rootA.SetActive(false);
        rootB.SetActive(false);
        rootA.AddComponent<SelectableCharacterEntity>();
        rootB.AddComponent<SelectableCharacterEntity>();

        try
        {
            UserGear gearA = rootA.GetComponent<UserGear>();
            UserGear gearB = rootB.GetComponent<UserGear>();
            gearA.Initialize(0, CharacterRaceAnimation.MFighter);
            gearB.Initialize(0, CharacterRaceAnimation.MFighter);
            LobbyPawnAnimatorSetup.PrepareInactivePawn(rootA, CharacterRaceAnimation.MFighter, "hand");
            Animator animatorA = rootA.GetComponentInChildren<Animator>(true);
            RuntimeAnimatorController first = animatorA.runtimeAnimatorController;
            Assert.IsNotNull(first);
            Assert.IsTrue(LobbyPawnAnimatorSetup.IsSharedAnimatorController(first));
            Assert.IsNotNull(rootA.GetComponent<BaseAnimationController>());

            LobbyPawnAnimatorSetup.PrepareInactivePawn(rootB, CharacterRaceAnimation.MFighter, "hand");
            RuntimeAnimatorController second = rootB.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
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
        Assert.Greater(plan.LobbyWaitClipLoads.Count, 0);
        List<LobbyRosterPreloadScheduler.ResourceLoadEntry> queue =
            LobbyRosterPreloadScheduler.BuildDeduplicatedLoadQueue(plan);
        int waitLoads = 0;
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i].LoadKind == LobbyRosterPreloadScheduler.ResourceLoadKind.AnimationClip)
                waitLoads++;
        }

        Assert.AreEqual(2, waitLoads, "duplicate roster races should dedupe one wait + one walk clip preload each");
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i].LoadKind != LobbyRosterPreloadScheduler.ResourceLoadKind.AnimationClip)
                continue;
            Assert.IsNotNull(queue[i].Paths);
            Assert.Greater(queue[i].Paths.Count, 0);
            Assert.LessOrEqual(queue[i].Paths.Count, 2, "primary + optional alternate stem only");
        }
    }

    static AnimatorState FindState(ChildAnimatorState[] states, string stateName)
    {
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].state != null && states[i].state.name == stateName)
                return states[i].state;
        }

        return null;
    }

    static int FirstWeaponWithHandness(WeapongrpTable table, int handness)
    {
        foreach (var kv in table.WeaponGrps)
        {
            if (kv.Value != null && kv.Value.Handness == handness)
                return kv.Key;
        }

        Assert.Fail("no weapon with handness " + handness);
        return 0;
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