using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3280: Jan 2 Editor.log remainder — contract MoveState helper, despawn outlive, cylinder offsets, crossfade guard.</summary>
public sealed class Issue3280Jan2RemainderEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    const string MovementWireStopContractPath =
        "Assets/Scripts/Networking/Net/Contract/MovementWireStop.cs";

    static readonly int[] Jan2CylinderOriginSkillIds = { 8, 84, 271, 451, 1175, 1237 };

    static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

    readonly List<GameObject> _roots = new List<GameObject>();

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [TearDown]
    public void TearDown()
    {
        for (int i = _roots.Count - 1; i >= 0; i--)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }

        _roots.Clear();
    }

    static bool Present(string assetKey) => true;

    static SkillVisualCatalog LoadCatalog()
    {
        string table = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        string h5 = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt"));
        string skillgrp = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "dats/skillgrp.tsv")));
        string placement = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills/skill-effect-placement.tsv")));
        Assert.IsTrue(
            SkillVisualCatalog.TryParse(skillgrp, placement, table, h5, out SkillVisualCatalog catalog, out string error),
            error);
        return catalog;
    }

    [Test]
    public void MovementWireStop_lives_in_Fineage_Net_Contract_asm_with_expected_meta()
    {
        Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Scripts/Networking/Net/Contract/MovementWireStop.cs")));
        Assert.AreEqual(
            "a8f3c21e4b9d6e7048a1c2f3d5e60793",
            AssetDatabase.AssetPathToGUID(MovementWireStopContractPath));

        var msg = new MoveStateMsg { OriginX = 1, DestX = 1, OriginY = 2, DestY = 2, OriginZ = 3, DestZ = 3 };
        Assert.IsTrue(MovementWireStop.IsInPlaceMoveState(msg));
        msg.DestX = 0;
        Assert.IsFalse(MovementWireStop.IsInPlaceMoveState(msg));
    }

    [Test]
    public void RemoveObject_clears_detached_outlive_without_throwing()
    {
        const int CasterId = 3280011;
        GameObject outliveRoot = new GameObject("detached-outlive-3280");
        _roots.Add(outliveRoot);
        SkillCastVisualOutlive.AttachIfNeeded(outliveRoot, 3f, CasterId);
        Assert.IsNotNull(outliveRoot.GetComponent<SkillCastVisualOutlive>());

        World world = CreateMinimalWorld();
        MonsterEntity entity = CreateLivingMonster(CasterId);
        GetWorldRegistry(world).RegisterNpc(CasterId, entity);

        LogAssert.NoUnexpectedReceived();
        world.RemoveObject(CasterId);
        LogAssert.NoUnexpectedReceived();

        Assert.IsNull(GetWorldRegistry(world).GetOrNull(CasterId));
        Assert.IsTrue(outliveRoot == null, "detached outlive visual must be destroyed by RemoveObject cleanup");
    }

    [Test]
    public void CrossFadeInFixedTime_skips_missing_state_without_animator_goto_log()
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller);

        var root = new GameObject("missing-state-crossfade-3280");
        _roots.Add(root);
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        var body = root.AddComponent<BaseAnimationController>();

        var errors = new List<string>();
        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error && condition != null && condition.Contains("GotoState"))
                errors.Add(condition);
        }

        Application.logMessageReceived += OnLog;
        try
        {
            LogAssert.NoUnexpectedReceived();
            body.CrossFadeInFixedTime("wait_1HS", 0.2f);
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(0, errors.Count, string.Join("; ", errors));

            var noAnimator = new GameObject("no-animator-crossfade-3280");
            _roots.Add(noAnimator);
            var bodyNoAnim = noAnimator.AddComponent<BaseAnimationController>();
            LogAssert.NoUnexpectedReceived();
            Assert.DoesNotThrow(() => bodyNoAnim.CrossFadeInFixedTime(MonsterAnim.Wait, 0.2f));
            LogAssert.NoUnexpectedReceived();

            MethodInfo drive = typeof(BaseAnimationController).GetMethod(
                "DriveCrossFadeInFixedTime",
                InstanceNonPublic);
            Assert.IsNotNull(drive);
            Assert.DoesNotThrow(() =>
                drive.Invoke(
                    bodyNoAnim,
                    new object[] { MonsterAnim.Wait, Animator.StringToHash(MonsterAnim.Wait), 0.2f, 0, 0f }));
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
        }
    }

    [Test]
    public void Jan2_playtest_relative_cylinder_casting_rows_build_on_player_with_trail_bone()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        var readySkillIds = new List<int>();
        var notReady = new List<string>();
        for (int i = 0; i < Jan2CylinderOriginSkillIds.Length; i++)
        {
            int skillId = Jan2CylinderOriginSkillIds[i];
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, Present);
            if (resolution.Status == SkillVisualStatus.Ready)
                readySkillIds.Add(skillId);
            else
                notReady.Add(skillId + "=" + resolution.Status);
        }

        Assert.Greater(
            readySkillIds.Count,
            0,
            "expected at least one Ready skill from Jan2 list; not ready: " + string.Join(", ", notReady));

        PlayerEntity pawn = PlayerWithTrailBone();
        var cylinderOriginErrors = new List<string>();
        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error
                && condition != null
                && condition.Contains("field=cylinder_center_delta: attachment has no cylinder origin"))
            {
                cylinderOriginErrors.Add(condition);
            }
        }

        Application.logMessageReceived += OnLog;
        try
        {
            for (int i = 0; i < readySkillIds.Count; i++)
            {
                int skillId = readySkillIds[i];
                SkillVisualResolution resolution = catalog.Resolve(skillId, 1, Present);
                Assert.IsTrue(
                    SkillVisualPlayback.TryBuildParts(pawn, resolution, pawn.Identity.Id, out CompositePart[] parts),
                    "skill " + skillId + " visual parts");
                Assert.Greater(parts.Length, 0, "skill " + skillId);
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            Object.DestroyImmediate(pawn.gameObject);
        }

        Assert.AreEqual(0, cylinderOriginErrors.Count, string.Join("\n", cylinderOriginErrors));
    }

    static WorldEntityRegistry<Entity> GetWorldRegistry(World world) =>
        (WorldEntityRegistry<Entity>)typeof(World).GetField("_entities", InstanceNonPublic).GetValue(world);

    World CreateMinimalWorld()
    {
        var worldGo = new GameObject("world-3280-outlive");
        _roots.Add(worldGo);
        World world = worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", InstanceNonPublic).SetValue(world, new WorldEntityRegistry<Entity>());
        typeof(World).GetField("_visibility", InstanceNonPublic).SetValue(world, new NoopVisibilityRoster());
        typeof(World).GetField("_moveRoster", InstanceNonPublic).SetValue(world, new NoopMoveRoster());
        typeof(World).GetField("_entityActions", InstanceNonPublic).SetValue(world, new NoopEntityActionRoster());
        typeof(World).GetField("_animationRoster", InstanceNonPublic).SetValue(world, new NoopAnimationRoster());
        return world;
    }

    MonsterEntity CreateLivingMonster(int objectId)
    {
        var go = new GameObject("monster-" + objectId);
        _roots.Add(go);
        var entity = go.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            Name = "monster-" + objectId,
            EntityType = EntityType.Monster,
        };
        return entity;
    }

    static PlayerEntity PlayerWithTrailBone(float weaponBoneLocalY = 1.2f)
    {
        var go = new GameObject("jan2-trail-player");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 42, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();

        var weaponBone = new GameObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(go.transform, false);
        weaponBone.localPosition = new Vector3(0f, weaponBoneLocalY, 0f);
        return pawn;
    }

    sealed class NoopVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class NoopMoveRoster : IMoveRoster
    {
        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    sealed class NoopEntityActionRoster : IEntityActionRoster
    {
        public void Remove(IWorldEntity entity) { }
    }

    sealed class NoopAnimationRoster : IAnimationRoster
    {
        public void UnregisterController(EntityHandle expected) { }

        public void RetireUnanimated(int objectId) { }
    }
}