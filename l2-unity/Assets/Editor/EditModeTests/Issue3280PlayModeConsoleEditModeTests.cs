using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #3280: spawn-order motion graph bind, remote lazy graph (no false MotionPipeline error),
/// NPC locomotion clocks for AnimTween-only sequences (teleporter walk/run).
/// </summary>
public sealed class Issue3280PlayModeConsoleEditModeTests
{
    const int LocalObjectId = 3280001;
    const int RemoteObjectId = 3280002;

    static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    AnimTweenTable _savedAnimTweens;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _savedAnimTweens = TablePacketServices.AnimTweens;
        ControllerPacketServices.Bind(animations: _animations);
        AnimTweenTable.Instance.Initialize();
        InterludeSkeletalMeshAnimationTable.EnsureLoaded();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        AnimNotifyTable.Load();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations);
        TablePacketServices.Bind(animTweens: _savedAnimTweens);
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    static void StepControllerUpdate(BaseAnimationController body)
    {
        MethodInfo update = typeof(BaseAnimationController).GetMethod("Update", InstanceNonPublic);
        Assert.IsNotNull(update, "BaseAnimationController.Update");
        update.Invoke(body, null);
    }

    static void ClearEquippedWeapons(Gear gear)
    {
        foreach (string fieldName in new[] { "_rightHandWeapon", "_leftHandWeapon", "_leftHandShield" })
        {
            FieldInfo field = typeof(Gear).GetField(fieldName, InstanceNonPublic);
            Assert.IsNotNull(field, "Gear." + fieldName);
            field.SetValue(gear, null);
        }
    }

    static void SetWeaponAnim(Gear gear, string weapon)
    {
        FieldInfo weaponAnim = typeof(Gear).GetField("_weaponAnim", InstanceNonPublic);
        Assert.IsNotNull(weaponAnim, "Gear._weaponAnim");
        weaponAnim.SetValue(gear, weapon);
    }

    [Test]
    public void Local_player_spawn_bootstrap_binds_cast_graph_immediately_after_SetActive()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Elf/FElf/Player_FElf.prefab");
        Assert.IsNotNull(prefab, "Player_FElf prefab");
        GameObject root = Object.Instantiate(prefab);
        MotionGraphAvatar.EnsureForBarePawn(root);
        _roots.Add(root);
        root.SetActive(true);

        PlayerEntity hero = root.GetComponent<PlayerEntity>();
        PlayerAnimationController body = root.GetComponentInChildren<PlayerAnimationController>(true);
        PlayerGear gear = root.GetComponent<PlayerGear>();
        Assert.IsNotNull(hero);
        Assert.IsNotNull(body);
        Assert.IsNotNull(gear);

        hero.Identity = new EntityIdentity { Id = LocalObjectId, EntityType = EntityType.Player };
        typeof(Entity).GetField("_gear", InstanceNonPublic).SetValue(hero, gear);
        gear.Initialize(LocalObjectId, CharacterRaceAnimation.FElf);
        ClearEquippedWeapons(gear);
        SetWeaponAnim(gear, "1HS");

        _handles.Add(_animations.RegisterController(LocalObjectId, body, hero));
        EntitySpawnShared.InitializePlayerAnimation(body, hero);

        Assert.IsTrue(body.IsMotionGraphBound, "local hero must bind cast graph during spawn bootstrap");
        StepControllerUpdate(body);
    }

    [Test]
    public void Remote_user_first_Update_does_not_log_missing_cast_graph()
    {
        AnimatorOverrideController oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/FElf.overrideController");
        Assert.IsNotNull(oc);

        var root = new GameObject("User_FElf_" + RemoteObjectId);
        _roots.Add(root);
        root.SetActive(true);

        var user = root.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = RemoteObjectId, EntityType = EntityType.User };
        user.RaceId = CharacterRaceAnimation.FElf;
        var gear = root.AddComponent<UserGear>();
        gear.Initialize(RemoteObjectId, CharacterRaceAnimation.FElf);
        typeof(Entity).GetField("_gear", InstanceNonPublic).SetValue(user, gear);
        ClearEquippedWeapons(gear);
        SetWeaponAnim(gear, "1HS");

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        var body = root.AddComponent<NetworkAnimationController>();

        _handles.Add(_animations.RegisterController(RemoteObjectId, body, user));
        EntitySpawnShared.InitializePlayerAnimation(body, user);
        Assert.IsFalse(body.IsMotionGraphBound, "remote spawn keeps lazy graph bind");

        var errors = new List<string>();
        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error && condition.Contains("[MotionPipeline]"))
                errors.Add(condition);
        }

        Application.logMessageReceived += OnLog;
        try
        {
            StepControllerUpdate(body);
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
        }

        Assert.AreEqual(0, errors.Count, "unexpected MotionPipeline errors: " + string.Join("; ", errors));
    }

    [Test]
    public void Teleporter_FHuman_walk_and_run_resolve_official_locomotion_clock()
    {
        const string meshAnim = "a_teleporter_FHuman_anim";
        MethodInfo tryOfficialCycle = typeof(PlayerLocomotionPlayback).GetMethod(
            "TryOfficialCycle",
            StaticNonPublic);
        Assert.IsNotNull(tryOfficialCycle, "PlayerLocomotionPlayback.TryOfficialCycle");

        foreach (string clip in new[] { "a_teleporter_FHuman_m00.ao_Walk", "a_teleporter_FHuman_m00.ao_run" })
        {
            string sequence = clip.IndexOf("Walk", System.StringComparison.Ordinal) >= 0 ? "Walk" : "run";
            Assert.IsFalse(
                AnimNotifyTable.TryGetSequenceClock(meshAnim, sequence, out _, out _),
                "teleporter locomotion uses AnimTween clock, not anim-sequences walk/run aliases");

            object[] args = { meshAnim, clip, 0f, null };
            Assert.IsTrue((bool)tryOfficialCycle.Invoke(null, args), clip + ": TryOfficialCycle");
            Assert.Greater((float)args[2], 0f, clip + ": official cycle seconds");
            Assert.IsNull(args[3], clip + ": " + args[3]);
        }
    }

    [Test]
    public void Teleporter_FHuman_ao_Wait_resolves_without_ambiguous_sequence_error()
    {
        Assert.IsTrue(
            AnimNotifySequenceResolver.TryResolve(
                "a_teleporter_FHuman_m00.ao_Wait",
                "a_teleporter_FHuman_anim",
                out string animation,
                out string sequence,
                out string error),
            error);
        Assert.IsNull(error);
        Assert.AreEqual("a_teleporter_FHuman_anim", animation);
        Assert.IsNotNull(sequence);
    }
}