using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2744: Berserker Spirit (1062) PTRS_Actor Fury meshes, placement, and runtime character yaw.
/// </summary>
public sealed class SkillVisualBerserkerSpirit2744EditModeTests
{
    const int BerserkerSpirit = 1062;
    const int TargetNpcId = 88002;
    const string FuryPrefabResource =
        "Data/Effects/bl_berserker_spirit_v1062/bl_berserker_spirit_ta/bl_berserker_spirit_ta";
    const string MeshPassShaderPath =
        "Assets/Resources/Data/Shaders/Skills/Common/MeshEmitter/L2FxUnifiedMeshEmitter.Pass.hlsl";

    readonly List<GameObject> _objects = new List<GameObject>();
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [TearDown]
    public void TearDown()
    {
        ControllerPacketServices.EditorClearGameWorldBinding();
        foreach (GameObject go in _objects)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _objects.Clear();
        LogAssert.ignoreFailingMessages = false;
    }

    [Test]
    public void Unified_mesh_shader_uses_ptrs_actor_transform_when_transform_mode_is_one()
    {
        string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", MeshPassShaderPath));
        Assert.IsTrue(File.Exists(fullPath), "Missing shader pass: " + MeshPassShaderPath);
        string source = File.ReadAllText(fullPath);
        Assert.IsTrue(source.Contains("_TransformMode > 0.5"), "TransformMode branch missing in mesh pass");
        Assert.IsTrue(
            source.Contains("L2FxPTRSActor_TransformLocalMeshUnity"),
            "PTRS_Actor mesh transform must be wired in L2FxUnifiedMeshEmitter.Pass.hlsl");
    }

    [Test]
    public void Berserker_spirit_1062_fury_meshes_rotate_with_character_yaw_at_runtime()
    {
        GameObject prefab = Resources.Load<GameObject>(FuryPrefabResource);
        Assert.NotNull(prefab, FuryPrefabResource);
        LogAssert.ignoreFailingMessages = true;

        float[] yaws = { 0f, 90f, 180f };
        Vector3? baselineLocal = null;

        for (int i = 0; i < yaws.Length; i++)
        {
            float hostYawDegrees = yaws[i];
            GameObject host = NewObject("ptrs-host-" + hostYawDegrees);
            host.transform.rotation = Quaternion.Euler(0f, hostYawDegrees, 0f);

            GameObject instance = UnityEngine.Object.Instantiate(prefab, host.transform);
            _objects.Add(instance);

            Transform fury = instance.transform.Find("MeshEmitter4");
            Assert.NotNull(fury, "MeshEmitter4 child");
            MeshRenderer renderer = fury.GetComponentInChildren<MeshRenderer>(true);
            Assert.NotNull(renderer, "Fury mesh renderer");

            Material mat = renderer.sharedMaterial;
            Assert.AreEqual(1f, mat.GetFloat("_TransformMode"), 1e-5f, "precondition: PTRS _TransformMode");

            var block = new MaterialPropertyBlock();
            block.SetFloat("_UseManualAge", 1f);
            block.SetFloat("_ManualAge", 0.25f);
            renderer.SetPropertyBlock(block);

            Vector3 localOnHost = host.transform.InverseTransformPoint(renderer.bounds.max);
            if (baselineLocal == null)
            {
                baselineLocal = localOnHost;
            }
            else
            {
                Assert.AreEqual(baselineLocal.Value.x, localOnHost.x, 0.04f,
                    "Fury mesh stays in character space at yaw " + hostYawDegrees);
                Assert.AreEqual(baselineLocal.Value.y, localOnHost.y, 0.04f,
                    "Fury mesh stays in character space at yaw " + hostYawDegrees);
                Assert.AreEqual(baselineLocal.Value.z, localOnHost.z, 0.04f,
                    "Fury mesh stays in character space at yaw " + hostYawDegrees);
            }
        }
    }

    [Test]
    public void Berserker_spirit_1062_shot_buff_on_other_player_uses_target_not_caster()
    {
        PlayerEntity caster = LocalCaster("caster");
        float halfHeightM = 23f / L2WorldUnits.UuPerMeter;
        MonsterEntity target = TargetNpc(new Vector3(8f, 0f, 0f), halfHeightM);
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, BerserkerSpirit, TargetNpcId, world);
        CompositePart ta = FindPart(parts, "bl_berserker_spirit_ta");
        Assert.NotNull(ta);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, ta.spawnAttachmentPoint);
        Assert.IsTrue(ta.follow);
        Assert.IsTrue(ta.spawnOffsetLocal);
        Assert.AreEqual(halfHeightM, ta.spawnOffset.y, 0.001f, "catalog offset_z=+1 relative to cylinder half-height");

        Vector3 spawn = SpawnWorldFromPart(ta, caster, target, target.transform);
        Assert.Less(DistanceXZ(spawn, target.transform.position), 1.5f);
        Assert.Greater(DistanceXZ(spawn, caster.transform.position), 5f);
        Assert.AreEqual(2f * halfHeightM, spawn.y, 0.05f, "cylinder top = center + halfHeight = 2*halfHeightM from feet");
    }

    [TestCase(18f, 9f, "dwarf")]
    [TestCase(31f, 9f, "orc")]
    public void Berserker_spirit_1062_shot_sits_at_cylinder_top_for_dwarf_and_orc(float chUu, float rUu, string label)
    {
        PlayerEntity caster = LocalCaster("caster-" + label, chUu, rUu);
        float halfHeightM = chUu / L2WorldUnits.UuPerMeter;
        MonsterEntity target = TargetNpc(Vector3.zero, halfHeightM, rUu / L2WorldUnits.UuPerMeter);
        GameObject worldGo = NewObject("world-" + label);
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, BerserkerSpirit, TargetNpcId, world);
        CompositePart ta = FindPart(parts, "bl_berserker_spirit_ta");
        Assert.NotNull(ta, label);

        Vector3 spawn = SpawnWorldFromPart(ta, caster, target, target.transform);
        Assert.AreEqual(2f * halfHeightM, spawn.y, 0.05f, label + " cylinder top");
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    PlayerEntity LocalCaster(string name, float chUu = 23f, float rUu = 9f)
    {
        GameObject go = NewObject(name);
        PlayerEntity player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = 1001, Name = name, EntityType = EntityType.Player, PlayerClass = 0 };
        player.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = chUu, CollisionRadius = rUu };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, player.Appearance);
        return player;
    }

    MonsterEntity TargetNpc(Vector3 worldPos, float halfHeightM, float radiusM = 9f / L2WorldUnits.UuPerMeter)
    {
        GameObject go = NewObject("target");
        go.transform.position = worldPos;
        MonsterEntity npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { Id = TargetNpcId, Name = "mob", EntityType = EntityType.Monster, NpcId = 0 };
        npc.Appearance = new Appearance { CollisionHeight = halfHeightM, CollisionRadius = radiusM };
        return npc;
    }

    static void RegisterTarget(World world, Entity target)
    {
        var entities = new WorldEntityRegistry<Entity>();
        entities.RegisterNpc(target.Identity.Id, target);
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(world, entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    static CompositePart[] BuildParts(PlayerEntity caster, int skillId, int targetId, World world)
    {
        ControllerPacketServices.Bind(gameWorld: world);
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(skillId, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts),
            "skill " + skillId);
        return parts;
    }

    static CompositePart FindPart(CompositePart[] parts, string assetKey)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null && string.Equals(parts[i].name, assetKey, System.StringComparison.OrdinalIgnoreCase))
                return parts[i];
        }

        return null;
    }

    static Vector3 SpawnWorldFromPart(CompositePart part, PlayerEntity caster, Entity targetEntity, Transform targetTransform)
    {
        var ctx = new EffectResolveContext
        {
            CasterEntity = caster,
            CasterTransform = caster.transform,
            TargetEntity = targetEntity,
            TargetTransform = targetTransform,
        };
        Assert.IsTrue(part.TryResolveSpawn(Resolver, ctx, out Transform follow, out Vector3 anchor), "spawn resolve");
        return CompositeEffectUtilities.ResolveV2PartSpawnPosition(
            follow,
            anchor,
            part.spawnOffset,
            part.spawnOffsetLocal,
            part.boneAliasLocalOffset);
    }

    static float DistanceXZ(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}