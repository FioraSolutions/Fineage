using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2745: Magic Barrier (1036) VelocityScale export, placement, and bake guards.
/// Original VelocityScale: lineageeffect.u.part01.json export wh_magic_barrier_ta / VertMeshEmitter0.
/// </summary>
public sealed class SkillVisualMagicBarrier2745EditModeTests
{
    const int MagicBarrier = 1036;
    const int TargetNpcId = 88003;
    const string BarrierFolder = "Assets/Resources/Data/Effects/wh_heal_v1036/wh_magic_barrier_ta";
    const string BarrierUcPath = "Assets/Resources/Data/Effects/wh_heal_v1036/wh_magic_barrier_ta.uc";
    const string HealSiblingUcPath = "Assets/Resources/Data/Effects/wh_heal_v1036/wh_heal_ca.uc";
    const string InterludeVelocityScaleSource =
        "l2-unity/docs/interlude-ref/packages/usk-dump/lineageeffect.u.part01.json";

    // wh_magic_barrier_ta VertMeshEmitter0 VelocityScale (RelativeVelocity Z in UE space).
    static readonly float[] ExpectedTimes = { 0f, 0.29f, 0.5f, 0.6f };
    static readonly float[] ExpectedZScales = { 5f, 0f, 0f, 0f };
    const float BarrierLifetimeSeconds = 2f;
    const float UnitStartVelocityUeZ = 1f;

    static readonly string HealSiblingUcMd5 = "42467f21089c8fa3a01bfe7fb42f5b0e";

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
    public void Magic_barrier_1036_VertMeshEmitter0_velocity_scale_exported()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFile(BarrierUcPath, out List<UcEmitterDefinition> emitters, out string err),
            err);

        UcEmitterDefinition vert = emitters.Find(e => e.EmitterName == "VertMeshEmitter0");
        Assert.NotNull(vert);
        Assert.IsTrue(vert.UseVelocityScale);
        Assert.AreEqual(4, vert.VelocityScaleKeys.Count);

        for (int i = 0; i < 4; i++)
        {
            UcVectorScaleKey k = vert.VelocityScaleKeys[i];
            Assert.AreEqual(ExpectedTimes[i], k.RelativeTime, 1e-5f, "key " + i + " time");
            Assert.AreEqual(0f, k.RelativeValue.x, 1e-5f, "key " + i + " X");
            Assert.AreEqual(0f, k.RelativeValue.y, 1e-5f, "key " + i + " Y");
            Assert.AreEqual(ExpectedZScales[i], k.RelativeValue.z, 1e-5f, "key " + i + " Z");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(BarrierFolder + "/VertMeshEmitter0.mat");
        Assert.NotNull(mat);
        Assert.AreEqual(1f, mat.GetFloat("_UseVelocityScale"), 1e-5f);
        Assert.AreEqual(4f, mat.GetFloat("_VelocityScaleCount"), 1e-5f);
        for (int i = 0; i < 4; i++)
        {
            Vector4 key = mat.GetVector("_VelocityScaleKey" + i);
            Assert.AreEqual(ExpectedTimes[i], key.x, 1e-5f, "mat key " + i + " time");
            Assert.AreEqual(0f, key.y, 1e-5f, "mat key " + i + " X");
            Assert.AreEqual(0f, key.z, 1e-5f, "mat key " + i + " Y");
            Assert.AreEqual(ExpectedZScales[i], key.w, 1e-5f, "mat key " + i + " Z");
        }
    }

    [TestCase(0.5f, "25%")]
    [TestCase(1.0f, "50%")]
    [TestCase(2.0f, "100%")]
    public void Magic_barrier_VertMeshEmitter0_velocity_scale_displacement_matches_shader_integral(
        float ageSeconds,
        string lifetimeLabel)
    {
        float dispUeZ = IntegrateVelocityMidpointUeZ(UnitStartVelocityUeZ, ageSeconds, BarrierLifetimeSeconds, repeats: 0f);
        Vector3 dispUnity = VectorUtils.ConvertPosToUnity(new Vector3(0f, 0f, dispUeZ));
        float expectedY = dispUnity.y;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(BarrierFolder + "/VertMeshEmitter0.mat");
        Assert.NotNull(mat);
        float lifetime = mat.GetVector("_LifetimeRange").x;
        Assert.AreEqual(BarrierLifetimeSeconds, lifetime, 1e-5f);

        float fromMaterialKeys = IntegrateFromMaterialKeys(mat, ageSeconds, lifetime);
        Assert.AreEqual(expectedY, fromMaterialKeys, 1e-4f, lifetimeLabel + " lifetime displacement (UE Z → Unity Y)");
    }

    [Test]
    public void Magic_barrier_1036_catalog_yaw_16416_maps_to_spawn_euler()
    {
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(MagicBarrier, 1, _ => true);
        SkillVisualAction shot = resolution.Actions.Find(
            a => string.Equals(a.EffectClass, "wh_magic_barrier_ta", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(shot);
        Assert.AreEqual(16416f, shot.RotationYaw, 1f);

        Vector3 expected = VectorUtils.ConvertRotToUnity(new Vector3(0f, 16416f, 0f));
        PlayerEntity caster = LocalCaster("caster");
        MonsterEntity target = TargetNpc(Vector3.zero);
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);
        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        CompositePart ta = FindPart(parts, "wh_magic_barrier_ta");
        Assert.NotNull(ta);
        Assert.AreEqual(expected, ta.spawnEuler, "rotation_yaw 16416 → spawnEuler");
    }

    [Test]
    public void Magic_barrier_1036_shot_on_target_places_at_cylinder_top()
    {
        PlayerEntity caster = LocalCaster("caster");
        float halfHeightM = 23f / L2WorldUnits.UuPerMeter;
        MonsterEntity target = TargetNpc(new Vector3(6f, 0f, 0f), halfHeightM);
        GameObject worldGo = NewObject("world");
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart[] parts = BuildParts(caster, TargetNpcId, world);
        CompositePart ta = FindPart(parts, "wh_magic_barrier_ta");
        Assert.NotNull(ta);
        Assert.AreEqual(halfHeightM, ta.spawnOffset.y, 0.001f);

        Vector3 spawn = SpawnWorldFromPart(ta, caster, target, target.transform);
        Assert.AreEqual(2f * halfHeightM, spawn.y, 0.05f);
        Assert.Less(DistanceXZ(spawn, target.transform.position), 1.5f);
        Assert.Greater(DistanceXZ(spawn, caster.transform.position), 4f);
    }

    [TestCase(18f, 9f, "dwarf")]
    [TestCase(31f, 9f, "orc")]
    public void Magic_barrier_1036_shot_sits_at_cylinder_top_for_dwarf_and_orc(float chUu, float rUu, string label)
    {
        PlayerEntity caster = LocalCaster("caster-" + label, chUu, rUu);
        float halfHeightM = chUu / L2WorldUnits.UuPerMeter;
        MonsterEntity target = TargetNpc(Vector3.zero, halfHeightM, rUu / L2WorldUnits.UuPerMeter);
        GameObject worldGo = NewObject("world-" + label);
        World world = worldGo.AddComponent<World>();
        RegisterTarget(world, target);

        CompositePart ta = FindPart(BuildParts(caster, TargetNpcId, world), "wh_magic_barrier_ta");
        Assert.NotNull(ta, label);
        Vector3 spawn = SpawnWorldFromPart(ta, caster, target, target.transform);
        Assert.AreEqual(2f * halfHeightM, spawn.y, 0.05f, label);
    }

    [Test]
    public void Missing_velocity_scale_keys_fail_material_configure_and_leave_disk_material_unchanged()
    {
        string matPath = BarrierFolder + "/VertMeshEmitter0.mat";
        string fullMatPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", matPath));
        string beforeHash = Md5File(fullMatPath);

        var emitter = new UcEmitterDefinition
        {
            EmitterName = "VertMeshEmitter0",
            ClassName = "VertMeshEmitter",
            UseVelocityScale = true,
        };

        var material = new Material(Shader.Find(L2EffectGeneratorMaterialConfigurator.MeshShaderName));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("VelocityScale keys are missing"));
        string status = L2EffectGeneratorMaterialConfigurator.Configure(material, emitter, null, effectClassName: "wh_magic_barrier_ta");
        Assert.IsTrue(status.StartsWith("ERROR:", StringComparison.Ordinal), status);

        string afterHash = Md5File(fullMatPath);
        Assert.AreEqual(beforeHash, afterHash, "failed bake must not rewrite VertMeshEmitter0.mat on disk");
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Wh_heal_v1036_sibling_wh_heal_ca_uc_unchanged()
    {
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", HealSiblingUcPath));
        Assert.AreEqual(HealSiblingUcMd5, Md5File(full), "wh_heal_ca.uc must stay untouched when rebaking magic barrier only");
    }

    static float IntegrateFromMaterialKeys(Material mat, float ageSeconds, float lifetime)
    {
        float dispUeZ = IntegrateVelocityMidpointUeZ(
            UnitStartVelocityUeZ,
            ageSeconds,
            lifetime,
            mat.GetFloat("_VelocityScaleRepeats"),
            ReadScaleKeys(mat));
        return VectorUtils.ConvertPosToUnity(new Vector3(0f, 0f, dispUeZ)).y;
    }

    static (float time, float z)[] ReadScaleKeys(Material mat)
    {
        int count = Mathf.RoundToInt(mat.GetFloat("_VelocityScaleCount"));
        var keys = new (float, float)[count];
        for (int i = 0; i < count; i++)
        {
            Vector4 key = mat.GetVector("_VelocityScaleKey" + i);
            keys[i] = (key.x, key.w);
        }

        return keys;
    }

    // Mirrors L2FxHE_VectorScale.hlsl midpoint integration (Z axis).
    static float IntegrateVelocityMidpointUeZ(
        float startVz,
        float ageSeconds,
        float lifetime,
        float repeats,
        (float time, float z)[] keys = null)
    {
        if (ageSeconds <= 0f)
            return 0f;
        keys ??= BuildDefaultKeys();
        const int steps = 16;
        float dt = ageSeconds / steps;
        float disp = 0f;
        for (int s = 0; s < steps; s++)
        {
            float t = (s + 0.5f) * dt;
            float lifeNorm = Mathf.Clamp01(t / Mathf.Max(lifetime, 1e-4f));
            float phase = ((repeats + 1f) * lifeNorm) % 1f;
            disp += startVz * SamplePhaseZ(phase, keys) * dt;
        }

        return disp;
    }

    static (float time, float z)[] BuildDefaultKeys()
    {
        var keys = new (float, float)[ExpectedTimes.Length];
        for (int i = 0; i < ExpectedTimes.Length; i++)
            keys[i] = (ExpectedTimes[i], ExpectedZScales[i]);
        return keys;
    }

    static float SamplePhaseZ(float phase, (float time, float z)[] keys)
    {
        float p = Mathf.Clamp01(phase);
        int next = 0;
        while (next < keys.Length && keys[next].time < p)
            next++;

        if (next >= keys.Length)
            return keys[keys.Length - 1].z;

        if (next == 0)
        {
            if (Mathf.Abs(keys[0].time) <= 1e-6f)
                return keys[0].z;
            return Mathf.Lerp(1f, keys[0].z, p / keys[0].time);
        }

        float t0 = keys[next - 1].time;
        float t1 = keys[next].time;
        float z0 = keys[next - 1].z;
        float z1 = keys[next].z;
        float denom = t1 - t0;
        if (Mathf.Abs(denom) <= 1e-6f)
            return z1;
        return Mathf.Lerp(z0, z1, (p - t0) / denom);
    }

    static string Md5File(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        byte[] hash;
        using (MD5 md5 = MD5.Create())
            hash = md5.ComputeHash(bytes);
        var sb = new StringBuilder(hash.Length * 2);
        for (int i = 0; i < hash.Length; i++)
            sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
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

    MonsterEntity TargetNpc(Vector3 worldPos, float halfHeightM = 23f / L2WorldUnits.UuPerMeter, float radiusM = 9f / L2WorldUnits.UuPerMeter)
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

    static CompositePart[] BuildParts(PlayerEntity caster, int targetId, World world)
    {
        ControllerPacketServices.Bind(gameWorld: world);
        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(MagicBarrier, 1, _ => true);
        Assert.IsTrue(SkillVisualPlayback.TryBuildParts(caster, resolution, targetId, out CompositePart[] parts));
        return parts;
    }

    static CompositePart FindPart(CompositePart[] parts, string assetKey)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null && string.Equals(parts[i].name, assetKey, StringComparison.OrdinalIgnoreCase))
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
        Assert.IsTrue(part.TryResolveSpawn(Resolver, ctx, out Transform follow, out Vector3 anchor));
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