using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3284 / #3184: mob pick collider matches grounded Wait-pose mesh, not a volume shifted above the body.</summary>
public sealed class MobPickVolume3284EditModeTests
{
    const string FoxPrefab = "Assets/Resources/Data/Animations/LineageMonsters/fox_m00/fox_m00.prefab";
    const string FoxWaitClip =
        "Assets/Resources/Data/Animations/LineageMonsters/fox_m00/young_fox_m00.ao_Wait.anim";
    const string GuardPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_guard_MElf_m00/a_guard_MElf_m00.prefab";
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";

    const int BeardedKeltirNpcId = 20481;
    const int KendellNpcId = 30218;
    const int WolfNpcId = 20120;

    static readonly LayerMask TestClickThroughMask = 23158;

    readonly List<GameObject> _tearDown = new List<GameObject>();

    [SetUp]
    public void SetUp() => NpcPickVolumeBounds.ClearForTests();

    [TearDown]
    public void TearDown()
    {
        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                Object.DestroyImmediate(_tearDown[i]);
        }

        _tearDown.Clear();
        NpcPickVolumeBounds.ClearForTests();
    }

    [Test]
    public void Bearded_Keltir_fox_pick_wraps_grounded_wait_mesh_feet_through_head()
    {
        Npcgrp grp = LoadNpcgrpRow(BeardedKeltirNpcId);
        MonsterEntity mob = SpawnMobWithSpawnPipeline(FoxPrefab, grp, Vector3.zero, 1f);
        SampleWait(FoxWaitClip, mob.gameObject);
        ApplyVisualGroundingAndPick(mob);

        Bounds pick = PickBox(mob.gameObject).bounds;
        AssertMeshBodyMostlyInsidePick(mob.gameObject, pick, 0.08f);

        float rootY = mob.transform.position.y;
        Assert.LessOrEqual(pick.min.y, rootY + 0.12f, "pick feet near pawn root / floor");
        Assert.LessOrEqual(pick.max.y, MeshBodyBounds(mob.gameObject).max.y + 0.15f,
            "pick top must not sit far above grounded mesh (empty air above nameplate)");
    }

    [Test]
    public void Bearded_Keltir_fox_torso_ray_resolves_Entity_on_terrain()
    {
        Npcgrp grp = LoadNpcgrpRow(BeardedKeltirNpcId);
        MonsterEntity mob = SpawnMobWithSpawnPipeline(FoxPrefab, grp, Vector3.zero, 1f);
        SampleWait(FoxWaitClip, mob.gameObject);
        ApplyVisualGroundingAndPick(mob);
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f), "Terrain");
        Physics.SyncTransforms();

        BoxCollider pick = PickBox(mob.gameObject);
        Vector3 torso = pick.bounds.center;
        AssertResolveEntity(RayLookingAt(new Vector3(0f, 4f, -8f), torso), mob);
    }

    [Test]
    public void Kendell_guard_pick_after_visual_grounding_covers_legs()
    {
        Npcgrp grp = LoadNpcgrpRow(KendellNpcId);
        NpcEntity npc = SpawnNpcWithSpawnPipeline(GuardPrefab, grp, Vector3.zero);
        ApplyVisualGroundingAndPick(npc);

        BoxCollider pick = PickBox(npc.gameObject);
        Vector3 leg = new Vector3(pick.bounds.center.x, pick.bounds.min.y + 0.15f, pick.bounds.center.z);
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f), "Terrain");
        Physics.SyncTransforms();
        AssertResolveEntity(RayLookingAt(new Vector3(0f, 4f, -8f), leg), npc);
    }

    [Test]
    public void Large_scaled_wolf_pick_world_height_scales_once_with_draw_scale()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        const float drawScale = 2.4f;
        MonsterEntity mob = SpawnMobWithSpawnPipeline(WolfPrefab, grp, Vector3.zero, drawScale);
        ApplyVisualGroundingAndPick(mob);

        float radius;
        float halfHeight;
        EntitySpawnShared.ResolveNpcCollisionCylinder(WolfNpcId, grp, out radius, out halfHeight);
        float retailWorldHeight = halfHeight * 2f * drawScale;
        float pickWorldHeight = PickBox(mob.gameObject).bounds.size.y;

        Assert.Less(pickWorldHeight, retailWorldHeight * 2.2f,
            "pick must not double-scale drawScale in world space (#3237 regression)");
        Assert.Greater(pickWorldHeight, retailWorldHeight * 0.85f,
            "pick should still cover scaled retail cylinder height");
    }

    static void ApplyVisualGroundingAndPick(Entity entity)
    {
        GameObject go = entity.gameObject;
        NpcSpawnVisualGrounding.TryApply(go, out _);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        EntitySpawnShared.RefreshNpcPickVolumeAfterSpawnVisuals(go, entity);
        Physics.SyncTransforms();
    }

    MonsterEntity SpawnMobWithSpawnPipeline(string prefabPath, Npcgrp grp, Vector3 position, float drawScale)
    {
        GameObject inst = InstantiatePrefab(prefabPath, position, Quaternion.identity);
        inst.transform.localScale = Vector3.one * drawScale;
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);
        MonsterEntity entity = inst.GetComponentInChildren<MonsterEntity>(true)
            ?? inst.AddComponent<MonsterEntity>();
        entity.NpcData = new NpcData(new NpcName { Name = "mob" }, grp);
        if (entity.Identity == null)
        {
            entity.Identity = new EntityIdentity
            {
                Id = 328400 + entity.GetInstanceID(),
                EntityType = EntityType.Monster,
                NpcId = grp.NpcId,
            };
        }

        EntitySpawnShared.EnsureEntityClickArea(inst);
        return entity;
    }

    NpcEntity SpawnNpcWithSpawnPipeline(string prefabPath, Npcgrp grp, Vector3 position)
    {
        GameObject inst = InstantiatePrefab(prefabPath, position, Quaternion.identity);
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);
        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        entity.NpcData = new NpcData(new NpcName { Name = "npc" }, grp);
        if (entity.Identity == null)
        {
            entity.Identity = new EntityIdentity
            {
                Id = 328400 + entity.GetInstanceID(),
                EntityType = EntityType.NPC,
                NpcId = grp.NpcId,
            };
        }

        EntitySpawnShared.EnsureEntityClickArea(inst);
        return entity;
    }

    static void SampleWait(string clipPath, GameObject go)
    {
        AnimationClip wait = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        Assert.IsNotNull(wait, clipPath);
        wait.SampleAnimation(go, wait.length * 0.5f);
        Physics.SyncTransforms();
    }

    static Bounds MeshBodyBounds(GameObject go)
    {
        Renderer[] renderers = NpcPickVolumeBounds.CollectBodyRenderers(go);
        Assert.IsNotEmpty(renderers);
        Bounds world = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            world.Encapsulate(renderers[i].bounds);
        return world;
    }

    static void AssertMeshBodyMostlyInsidePick(GameObject go, Bounds pickWorld, float maxOutsideMeters)
    {
        Renderer[] renderers = NpcPickVolumeBounds.CollectBodyRenderers(go);
        Assert.IsNotEmpty(renderers);
        foreach (Renderer r in renderers)
        {
            Vector3[] probes =
            {
                r.bounds.min,
                r.bounds.max,
                r.bounds.center,
            };
            for (int i = 0; i < probes.Length; i++)
            {
                if (pickWorld.Contains(probes[i]))
                    continue;
                float miss = Vector3.Distance(pickWorld.ClosestPoint(probes[i]), probes[i]);
                Assert.LessOrEqual(miss, maxOutsideMeters, "mesh probe outside pick: " + probes[i]);
            }
        }
    }

    GameObject InstantiatePrefab(string path, Vector3 position, Quaternion rotation)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        GameObject inst = Object.Instantiate(prefab, position, rotation);
        inst.SetActive(true);
        _tearDown.Add(inst);
        return inst;
    }

    GameObject CreateGround(Vector3 position, Vector3 size, string layerName)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.position = position;
        go.transform.localScale = size;
        go.layer = LayerOrFail(layerName);
        _tearDown.Add(go);
        return go;
    }

    static BoxCollider PickBox(GameObject root)
    {
        Transform area = root.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        var box = area.GetComponent<BoxCollider>();
        Assert.IsNotNull(box);
        return box;
    }

    void AssertResolveEntity(Ray ray, Entity expected)
    {
        WorldPointerPick.Resolve(ray, 200f, TestClickThroughMask, null, null, null, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind, ray.ToString());
        Assert.AreSame(expected, pick.Entity);
    }

    static Ray RayLookingAt(Vector3 from, Vector3 target)
    {
        Vector3 dir = target - from;
        Assert.Greater(dir.sqrMagnitude, 0.0001f);
        return new Ray(from, dir.normalized);
    }

    static int LayerOrFail(string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        Assert.GreaterOrEqual(layer, 0, "missing layer " + layerName);
        return layer;
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        foreach (string line in File.ReadAllLines(NpcgrpPath))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success || int.Parse(id.Groups[1].Value) != npcId)
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            Match cls = Regex.Match(line, @"class_name=\[([^\]]*)\]");
            grp.ClassName = cls.Success ? cls.Groups[1].Value : null;
            Match mesh = Regex.Match(line, @"mesh_name=\[([^\]]*)\]");
            grp.Mesh = mesh.Success ? mesh.Groups[1].Value : null;
            Match r = Regex.Match(line, @"collision_radius=([-\d.]+)");
            Match h = Regex.Match(line, @"collision_height=([-\d.]+)");
            grp.CollisionRadius = r.Success
                ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            grp.CollisionHeight = h.Success
                ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }
}