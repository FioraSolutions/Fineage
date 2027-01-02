using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

/// <summary>
/// #3186 — per-pawn <see cref="IAnimationManager"/> on <see cref="BaseAnimationController"/>; lobby/world spawn wiring.
/// </summary>
public sealed class Issue3186AnimationManagerPerPawn3186EditModeTests
{
    const string LobbyPawnPath = "Assets/Resources/Data/Animations/Human/FFighter/Pawn_FFighter.prefab";
    static readonly BindingFlags InstanceNonPublic =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    IAnimationManager _previousPacketAnimations;
    bool _hadPacketBridge;

    [SetUp]
    public void SetUp()
    {
        _hadPacketBridge = AnimationPacketServices.Animations != null;
        _previousPacketAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.UnbindGameScope();
    }

    [TearDown]
    public void TearDown()
    {
        AnimationPacketServices.UnbindGameScope();
        if (_hadPacketBridge && _previousPacketAnimations != null)
            AnimationPacketServices.Bind(animations: _previousPacketAnimations);
    }

    [Test]
    public void TestD_animator_state_machine_scripts_do_not_reference_AnimationPacketServices_Animations()
    {
        string root = Path.Combine(Application.dataPath, "Scripts/Animation");
        Assert.IsTrue(Directory.Exists(root), root);
        var smbFiles = new List<string>();
        foreach (string path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path);
            if (!text.Contains("StateMachineBehaviour"))
                continue;
            if (text.Contains("AnimationPacketServices.Animations"))
                smbFiles.Add(path);
        }

        Assert.IsEmpty(
            smbFiles,
            "animator SMB sources must use BaseAnimationController.RequireAnimationManager, not AnimationPacketServices.Animations: "
            + string.Join(", ", smbFiles.Select(p => p.Replace(Application.dataPath, "Assets"))));
    }

    [Test]
    public void TestB_lobby_victory_PlayMotionClip_does_not_require_animation_packet_bridge()
    {
        using EditModeLobbyScopeHarness harness = EditModeLobbyScopeHarness.Create("3186-victory");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyPawnPath);
        Assert.IsNotNull(prefab, LobbyPawnPath);
        GameObject pawn = harness.Builder.BuildCharacterBaseInterlude(
            CharacterRaceAnimation.FFighter,
            new PlayerAppearance(),
            EntityType.Pawn);
        PrepareLobbyFighterGear(pawn);
        Logongrp slot = new Logongrp();
        harness.Creator.PlacePawn(pawn, slot, CharacterRaceAnimation.FFighter, "PawnA", new GameObject("slots"));

        Assert.IsNull(AnimationPacketServices.Animations);
        SelectableCharacterEntity selectable = pawn.GetComponent<SelectableCharacterEntity>();
        BaseAnimationController body = pawn.GetComponent<BaseAnimationController>();
        IAnimationManager manager = harness.Lobby.Resolve<IAnimationManager>();
        Assert.AreSame(manager, body.RequireAnimationManager());

        Assert.DoesNotThrow(() => Assert.IsTrue(selectable.TryPlayVictory()));
    }

    [Test]
    public void TestC_world_pawn_RegisterAnimation_wires_per_pawn_manager()
    {
        var world = new GameObject("world").AddComponent<World>();
        var manager = new AnimationManager();
        InjectWorldAnimations(world, manager);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Elf/FElf/User_FElf.prefab");
        Assert.IsNotNull(prefab);
        GameObject go = UnityEngine.Object.Instantiate(prefab);
        MotionGraphAvatar.EnsureForBarePawn(go);
        UserEntity user = go.GetComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = 4613186, EntityType = EntityType.User };
        NetworkAnimationController body = go.GetComponentInChildren<NetworkAnimationController>(true);

        EntitySpawnShared.BindPawnAnimationManager(body, manager, user.Identity.Id);
        Assert.AreSame(manager, body.RequireAnimationManager());
        EntitySpawnShared.RegisterAnimation(world, user.Identity.Id, body, user);
        Assert.AreEqual(user.Identity.Id, body.ObjectId);

        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(world.gameObject);
    }

    [UnityTest]
    public IEnumerator TestE_two_lobby_pawns_have_distinct_object_ids_and_isolated_wait_stop()
    {
        yield return new EnterPlayMode();
        try
        {
            using EditModeLobbyScopeHarness harness = EditModeLobbyScopeHarness.Create("3186-two-pawns");
            GameObject slots = new GameObject("slots");
            GameObject pawnA = SpawnLobbyPawn(harness, "PawnA", slots.transform);
            GameObject pawnB = SpawnLobbyPawn(harness, "PawnB", slots.transform);

            SelectableCharacterEntity selA = pawnA.GetComponent<SelectableCharacterEntity>();
            SelectableCharacterEntity selB = pawnB.GetComponent<SelectableCharacterEntity>();
            Assert.AreNotEqual(selA.AnimationObjectId, selB.AnimationObjectId);

            Animator animA = LobbyBodyAnimator(pawnA);
            Animator animB = LobbyBodyAnimator(pawnB);
            const string boolName = "wait_hand";
            AssumeAnimatorHasBool(animA, boolName);
            AssumeAnimatorHasBool(animB, boolName);

            animA.SetBool(boolName, true);
            animB.SetBool(boolName, true);

            animA.Play("wait_hand", 0, 0f);
            yield return null;
            animA.Update(0.02f);
            yield return null;

            Assert.IsFalse(animA.GetBool(boolName), "pawn A wait SMB should clear its wait bool via its own manager");
            Assert.IsTrue(animB.GetBool(boolName), "pawn B must keep wait_hand true — pawn A wait enter must not stop pawn B");

            UnityEngine.Object.Destroy(slots);
        }
        finally
        {
            AnimationPacketServices.UnbindGameScope();
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator TestA_lobby_wait_OnStateEnter_runs_with_packet_bridge_unbound()
    {
        yield return new EnterPlayMode();
        IAnimationManager previous = AnimationPacketServices.Animations;
        AnimationPacketServices.UnbindGameScope();
        EditModeLobbyScopeHarness harness = null;
        GameObject slots = null;
        try
        {
            harness = EditModeLobbyScopeHarness.Create("3186-wait-playmode");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyPawnPath);
            Assert.IsNotNull(prefab, LobbyPawnPath);
            slots = new GameObject("slots");
            GameObject pawn = harness.Builder.BuildCharacterBaseInterlude(
                CharacterRaceAnimation.FFighter,
                new PlayerAppearance(),
                EntityType.Pawn);
            PrepareLobbyFighterGear(pawn);
            harness.Creator.PlacePawn(pawn, new Logongrp(), CharacterRaceAnimation.FFighter, "PawnWait", slots);

            Assert.IsNull(AnimationPacketServices.Animations);
            Animator animator = LobbyBodyAnimator(pawn);
            const string boolName = "wait_hand";
            animator.SetBool(boolName, true);
            animator.Play("wait_hand", 0, 0f);
            yield return null;
            animator.Update(0.02f);
            yield return null;

            Assert.IsFalse(animator.GetBool(boolName),
                "PlayerStateWait.OnStateEnter must call StopCurrentAnimation on this pawn's manager");
        }
        finally
        {
            harness?.Dispose();
            if (slots != null)
                UnityEngine.Object.Destroy(slots);
            if (previous != null)
                AnimationPacketServices.Bind(animations: previous);
            else
                AnimationPacketServices.UnbindGameScope();
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator TestF_game_scope_unbind_then_lobby_wait_and_victory_succeed()
    {
        yield return new EnterPlayMode();
        IAnimationManager previousPacket = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: new AnimationManager());
        AnimationPacketServices.UnbindGameScope();
        Assert.IsNull(AnimationPacketServices.Animations);

        EditModeLobbyScopeHarness harness = null;
        GameObject slots = null;
        try
        {
            harness = EditModeLobbyScopeHarness.Create("3186-return-lobby");
            slots = new GameObject("slots");
            GameObject pawn = harness.Builder.BuildCharacterBaseInterlude(
                CharacterRaceAnimation.FFighter,
                new PlayerAppearance(),
                EntityType.Pawn);
            PrepareLobbyFighterGear(pawn);
            harness.Creator.PlacePawn(pawn, new Logongrp(), CharacterRaceAnimation.FFighter, "PawnReturn", slots);

            Animator animator = LobbyBodyAnimator(pawn);
            const string boolName = "wait_hand";
            animator.SetBool(boolName, true);
            animator.Play("wait_hand", 0, 0f);
            yield return null;
            animator.Update(0.02f);
            Assert.IsFalse(animator.GetBool(boolName));

            SelectableCharacterEntity selectable = pawn.GetComponent<SelectableCharacterEntity>();
            AnimationClip victory = FindVictoryClip(CharacterRaceAnimation.FFighter);
            Assert.IsNotNull(victory);
            Assert.DoesNotThrow(() =>
                harness.Lobby.Resolve<IAnimationManager>().PlayMotionClip(
                    pawn.GetComponent<BaseAnimationController>(),
                    victory));
        }
        finally
        {
            harness?.Dispose();
            if (slots != null)
                UnityEngine.Object.Destroy(slots);
            AnimationPacketServices.Bind(animations: previousPacket);
        }

        yield return new ExitPlayMode();
    }

    [Test]
    public void TestG_PlayerStateWait_OnStateEnter_skips_when_manager_unbound_on_inactive_pawn()
    {
        var root = new GameObject("wait-smb-inactive");
        root.SetActive(false);
        Animator animator = root.AddComponent<Animator>();
        root.AddComponent<BaseAnimationController>();
        var wait = new PlayerStateWait { parameterName = "wait_hand" };
        Assert.DoesNotThrow(() => wait.OnStateEnter(animator, default, 0));
        UnityEngine.Object.DestroyImmediate(root);
    }

    [Test]
    public void TestH_CastClipPlayable_PlayOneShot_returns_false_without_pawn_animation_manager()
    {
        using EditModeLobbyScopeHarness harness = EditModeLobbyScopeHarness.Create("3186-oneshot");
        GameObject pawn = harness.Builder.BuildCharacterBaseInterlude(
            CharacterRaceAnimation.FFighter,
            new PlayerAppearance(),
            EntityType.Pawn);
        PrepareLobbyFighterGear(pawn);
        harness.Creator.PlacePawn(pawn, new Logongrp(), CharacterRaceAnimation.FFighter, "PawnOneShot", new GameObject("slot"));

        BaseAnimationController body = pawn.GetComponent<BaseAnimationController>();
        AnimationClip clip = FindVictoryClip(CharacterRaceAnimation.FFighter);
        Assert.IsNotNull(clip);
        Assert.IsTrue(body.TryPlayOneShot(clip), "wired lobby pawn should play one-shot clips");

        System.Reflection.FieldInfo managerField = typeof(BaseAnimationController).GetField(
            "_animationManager",
            InstanceNonPublic);
        Assert.IsNotNull(managerField);
        managerField.SetValue(body, null);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[CastClip\] PlayOneShot missing IAnimationManager"));
        Assert.IsFalse(body.TryPlayOneShot(clip));
    }

    [Test]
    public void TestJ_monument_of_heroes_elf_obelisk_prefab_is_indexed_in_resources()
    {
        const string mesh = "LineageNPCs.heroes_obelisk_elf_m00";
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath),
            "NpcPrefabIndex must list " + mesh);
        const string expected = "Data/Animations/LineageNPCs/heroes_obelisk_elf_m00/heroes_obelisk_elf_m00";
        Assert.AreEqual(expected, resourcesPath);
        GameObject prefab = Resources.Load<GameObject>(resourcesPath);
        Assert.IsNotNull(prefab, "Resources prefab at " + resourcesPath);
    }

    static GameObject SpawnLobbyPawn(EditModeLobbyScopeHarness harness, string name, Transform parent)
    {
        GameObject pawn = harness.Builder.BuildCharacterBaseInterlude(
            CharacterRaceAnimation.FFighter,
            new PlayerAppearance(),
            EntityType.Pawn);
        PrepareLobbyFighterGear(pawn);
        GameObject slot = new GameObject(name + "_slot");
        slot.transform.SetParent(parent, false);
        harness.Creator.PlacePawn(pawn, new Logongrp(), CharacterRaceAnimation.FFighter, name, slot);
        return pawn;
    }

    static void PrepareLobbyFighterGear(GameObject pawn)
    {
        UserGear gear = pawn.GetComponent<UserGear>();
        Assert.IsNotNull(gear, "lobby FFighter pawn requires UserGear before PlacePawn");
        gear.Initialize(0, CharacterRaceAnimation.FFighter);
    }

    static Animator LobbyBodyAnimator(GameObject pawn)
    {
        BaseAnimationController body = pawn.GetComponent<BaseAnimationController>();
        Assert.IsNotNull(body, pawn.name + " missing BaseAnimationController");
        Animator animator = body.GetAnimator();
        Assert.IsNotNull(animator, pawn.name + " missing lobby body Animator");
        return animator;
    }

    static void AssumeAnimatorHasBool(Animator animator, string boolName)
    {
        for (int i = 0; i < animator.parameterCount; i++)
        {
            if (animator.GetParameter(i).name == boolName
                && animator.GetParameter(i).type == AnimatorControllerParameterType.Bool)
                return;
        }

        Assert.Fail("animator " + animator.name + " has no bool parameter " + boolName);
    }

    static AnimationClip FindVictoryClip(CharacterRaceAnimation race)
    {
        string raceName = race.ToString();
        string folder = CharacterAnimPaths.ClipsFolder(race);
        string[] names =
        {
            raceName + "_m000_b.ao_Social_victory_" + raceName,
            raceName + "_M000_b.ao_Social_victory_" + raceName,
        };
        for (int i = 0; i < names.Length; i++)
        {
            AnimationClip clip = Resources.Load<AnimationClip>(folder + names[i]);
            if (clip != null)
                return clip;
        }

        return null;
    }

    static void InjectWorldAnimations(World world, IAnimationManager manager)
    {
        var field = typeof(World).GetField("_animations", InstanceNonPublic);
        Assert.IsNotNull(field, "World._animations");
        field.SetValue(world, manager);
    }
}