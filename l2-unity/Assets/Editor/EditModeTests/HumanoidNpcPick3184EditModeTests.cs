using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3184: grounded humanoid pick volumes + walk-surface blocker policy (extends #3054 / #3017).</summary>
public sealed class HumanoidNpcPick3184EditModeTests
{
    const string GuardPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_guard_MElf_m00/a_guard_MElf_m00.prefab";
    const string AndelliaPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_common_people_FElf_m00/a_common_people_FElf_m00.prefab";
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";

    const int KendellNpcId = 30218;
    const int AndelliaNpcId = 30362;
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
    public void Kendell_30218_pick_volume_uses_wait_mesh_and_covers_head_and_feet()
    {
        PickMeasurementRow row = MeasureHumanoid(GuardPrefab, KendellNpcId, "kendell");
        LogPickRow("Sentinel Kendell 30218", row);
        Assert.IsTrue(row.UsedWaitBody, "Kendell must union Wait body mesh for pick");
        Assert.LessOrEqual(row.PickWorld.min.y, row.RootY + 0.08f, "pick feet at pawn root");
        Assert.Greater(row.PickWorld.max.y - row.PickWorld.min.y, row.RetailFullHeight * 1.15f,
            "pick height must exceed retail cylinder alone (head clicks)");
    }

    [Test]
    public void Andellia_30362_pick_volume_uses_wait_mesh_and_covers_head_and_feet()
    {
        PickMeasurementRow row = MeasureHumanoid(AndelliaPrefab, AndelliaNpcId, "andellia");
        LogPickRow("Andellia 30362", row);
        Assert.IsTrue(row.UsedWaitBody);
        Assert.LessOrEqual(row.PickWorld.min.y, row.RootY + 0.08f);
        Assert.Greater(row.PickWorld.max.y - row.PickWorld.min.y, row.RetailFullHeight * 1.15f);
    }

    [Test]
    public void Kendell_flat_terrain_legs_torso_head_resolve_Entity()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, Vector3.zero, Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(40f, 0.5f, 40f), "Terrain");
        AssertBodyZonesPickEntity(npc, new Vector3(0f, 5f, -8f));
    }

    [Test]
    public void Andellia_flat_terrain_legs_torso_head_resolve_Entity()
    {
        NpcEntity npc = SpawnHumanoid(AndelliaPrefab, AndelliaNpcId, Vector3.zero, Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(40f, 0.5f, 40f), "Terrain");
        AssertBodyZonesPickEntity(npc, new Vector3(0f, 5f, -8f));
    }

    [Test]
    public void Kendell_static_mesh_plaza_floor_legs_torso_head_resolve_Entity()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, Vector3.zero, Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(40f, 0.5f, 40f), "StaticMesh");
        AssertBodyZonesPickEntity(npc, new Vector3(0f, 6f, -10f));
    }

    [Test]
    public void Andellia_stone_stairs_legs_torso_head_resolve_Entity()
    {
        NpcEntity npc = SpawnHumanoid(AndelliaPrefab, AndelliaNpcId, new Vector3(0f, 0.6f, 2f), Quaternion.identity);
        CreateGround(new Vector3(0f, 0f, 0f), new Vector3(12f, 0.4f, 12f), "StaticMesh");
        CreateGround(new Vector3(0f, 0.3f, 1.2f), new Vector3(4f, 0.4f, 3f), "StaticMesh");
        CreateGround(new Vector3(0f, 0.6f, 2.2f), new Vector3(4f, 0.4f, 3f), "StaticMesh");
        Physics.SyncTransforms();
        AssertBodyZonesPickEntity(npc, new Vector3(0f, 4f, -4f));
    }

    [Test]
    public void Steep_slope_viewed_from_above_and_below_still_targets_npc()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, new Vector3(0f, 3.5f, 0f), Quaternion.identity);
        GameObject slope = CreateGround(Vector3.zero, new Vector3(24f, 0.5f, 24f), "Terrain");
        slope.transform.rotation = Quaternion.Euler(0f, 0f, 22f);
        Physics.SyncTransforms();
        BoxCollider pick = PickBox(npc.gameObject);
        Vector3 leg = new Vector3(pick.bounds.center.x, pick.bounds.min.y + 0.15f, pick.bounds.center.z);
        Vector3 head = new Vector3(pick.bounds.center.x, pick.bounds.max.y - 0.15f, pick.bounds.center.z);
        AssertResolveEntity(RayLookingAt(new Vector3(0f, 7f, -6f), head), npc);
        AssertResolveEntity(RayLookingAt(new Vector3(0f, 1f, -6f), leg), npc);
    }

    [Test]
    public void Steep_slope_foreground_walk_hit_does_not_treat_npc_as_underground()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, new Vector3(0f, 4f, 6f), Quaternion.identity);
        GameObject slope = CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f), "Terrain");
        slope.transform.rotation = Quaternion.Euler(0f, 0f, 18f);
        Physics.SyncTransforms();
        Vector3 torso = PickBox(npc.gameObject).bounds.center;
        Ray ray = RayLookingAt(new Vector3(-8f, 2f, -4f), torso);
        AssertResolveEntity(ray, npc);
    }

    [Test]
    public void Npc_behind_hill_is_not_pickable()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, new Vector3(0f, 0f, 12f), Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(50f, 0.5f, 50f), "Terrain");
        CreateSolid(new Vector3(0f, 3f, 6f), new Vector3(12f, 6f, 4f), "Terrain");
        Physics.SyncTransforms();
        Ray ray = RayLookingAt(new Vector3(0f, 2f, -8f), npc.transform.position + Vector3.up);
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
    }

    [Test]
    public void Head_visible_above_wall_picks_body_behind_wall_blocked()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, new Vector3(0f, 0f, 6f), Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f), "Terrain");
        CreateSolid(new Vector3(0f, 1.1f, 3f), new Vector3(6f, 2.2f, 0.35f), "StaticMeshBuildings");
        Physics.SyncTransforms();
        BoxCollider pick = PickBox(npc.gameObject);
        Vector3 head = new Vector3(pick.bounds.center.x, pick.bounds.max.y - 0.12f, pick.bounds.center.z);
        Vector3 belt = new Vector3(pick.bounds.center.x, pick.bounds.center.y, pick.bounds.center.z);
        AssertResolveEntity(RayLookingAt(new Vector3(0f, 2.2f, -6f), head), npc);
        Ray beltRay = RayLookingAt(new Vector3(0f, 1.6f, -6f), belt);
        Resolve(beltRay, out WorldPointerPick.Result blocked);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, blocked.PickKind);
    }

    [Test]
    public void Npc_on_bridge_not_pickable_from_below_deck()
    {
        NpcEntity npc = SpawnHumanoid(GuardPrefab, KendellNpcId, new Vector3(0f, 5f, 0f), Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(40f, 0.5f, 40f), "Terrain");
        CreateSolid(new Vector3(0f, 4.8f, 0f), new Vector3(6f, 0.35f, 10f), "AllowWalk");
        Physics.SyncTransforms();
        Ray ray = RayLookingAt(new Vector3(0f, 1f, -4f), npc.transform.position + Vector3.up);
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
    }

    [Test]
    public void Click_outside_feet_is_move_inside_legs_is_entity()
    {
        NpcEntity npc = SpawnHumanoid(AndelliaPrefab, AndelliaNpcId, Vector3.zero, Quaternion.identity);
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f), "Terrain");
        Physics.SyncTransforms();
        BoxCollider pick = PickBox(npc.gameObject);
        Vector3 beside = pick.bounds.center + new Vector3(pick.bounds.extents.x + 0.6f, 0.1f, 0f);
        Ray outside = RayLookingAt(new Vector3(beside.x, 4f, beside.z - 5f), beside);
        Resolve(outside, out WorldPointerPick.Result movePick);
        Assert.AreEqual(WorldPointerPick.Kind.Move, movePick.PickKind);

        Vector3 leg = new Vector3(pick.bounds.center.x, pick.bounds.min.y + 0.12f, pick.bounds.center.z);
        Ray inside = RayLookingAt(new Vector3(leg.x, 4f, leg.z - 6f), leg);
        AssertResolveEntity(inside, npc);
    }

    [Test]
    public void Small_wolf_and_large_scaled_wolf_pick_body_zones_on_terrain()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        MonsterEntity small = SpawnMob(WolfPrefab, grp, Vector3.zero, 1f);
        MonsterEntity large = SpawnMob(WolfPrefab, grp, new Vector3(4f, 0f, 0f), 2.4f);
        CreateGround(Vector3.zero, new Vector3(40f, 0.5f, 40f), "Terrain");
        Physics.SyncTransforms();
        AssertBodyZonesPickEntity(small, new Vector3(0f, 3f, -6f));
        AssertBodyZonesPickEntity(large, new Vector3(4f, 5f, -6f));
    }

    struct PickMeasurementRow
    {
        public bool UsedWaitBody;
        public Bounds PickWorld;
        public Bounds RetailCylinderWorld;
        public float RootY;
        public float RetailFullHeight;
    }

    PickMeasurementRow MeasureHumanoid(string prefabPath, int npcId, string name)
    {
        Npcgrp grp = LoadNpcgrpRow(npcId);
        GameObject inst = InstantiatePrefab(prefabPath, Vector3.zero, Quaternion.identity);
        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        EntitySpawnShared.EnsureEntityClickArea(inst);
        Bounds pickLocal = NpcPickVolumeBounds.ComputePickBoundsLocal(
            inst, npcId, grp, grp.CollisionRadius, grp.CollisionHeight, out bool usedWait);
        EntitySpawnShared.ApplyNpcPickVolume(inst, entity, grp);
        Physics.SyncTransforms();
        BoxCollider box = PickBox(inst);
        Bounds retailLocal = NpcPickVolumeBounds.RetailCylinderBoundsLocal(grp.CollisionRadius, grp.CollisionHeight);
        return new PickMeasurementRow
        {
            UsedWaitBody = usedWait,
            PickWorld = box.bounds,
            RetailCylinderWorld = TransformBounds(inst.transform, retailLocal),
            RootY = inst.transform.position.y,
            RetailFullHeight = grp.CollisionHeight * 2f,
        };
    }

    static void LogPickRow(string label, PickMeasurementRow row)
    {
        TestContext.WriteLine(
            label + " usedWaitBody=" + row.UsedWaitBody
            + " pickWorld minY=" + row.PickWorld.min.y.ToString("F3", CultureInfo.InvariantCulture)
            + " maxY=" + row.PickWorld.max.y.ToString("F3", CultureInfo.InvariantCulture)
            + " sizeY=" + (row.PickWorld.max.y - row.PickWorld.min.y).ToString("F3", CultureInfo.InvariantCulture)
            + " retailFullHeight=" + row.RetailFullHeight.ToString("F3", CultureInfo.InvariantCulture));
    }

    void AssertBodyZonesPickEntity(Entity npc, Vector3 cameraStyleFrom)
    {
        Physics.SyncTransforms();
        BoxCollider pick = PickBox(npc.gameObject);
        Vector3 leg = new Vector3(pick.bounds.center.x, pick.bounds.min.y + 0.12f, pick.bounds.center.z);
        Vector3 torso = pick.bounds.center;
        Vector3 head = new Vector3(pick.bounds.center.x, pick.bounds.max.y - 0.12f, pick.bounds.center.z);
        AssertResolveEntity(RayLookingAt(cameraStyleFrom, leg), npc);
        AssertResolveEntity(RayLookingAt(cameraStyleFrom, torso), npc);
        AssertResolveEntity(RayLookingAt(cameraStyleFrom, head), npc);
    }

    void AssertResolveEntity(Ray ray, Entity expected)
    {
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind, ray.ToString());
        Assert.AreSame(expected, pick.Entity);
    }

    NpcEntity SpawnHumanoid(string prefabPath, int npcId, Vector3 position, Quaternion rotation)
    {
        Npcgrp grp = LoadNpcgrpRow(npcId);
        GameObject inst = InstantiatePrefab(prefabPath, position, rotation);
        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        entity.NpcData = new NpcData(new NpcName { Name = "npc" }, grp);
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
                { Id = 318400 + entity.GetInstanceID(), EntityType = EntityType.NPC, NpcId = npcId };
        EntitySpawnShared.EnsureEntityClickArea(inst);
        EntitySpawnShared.ApplyNpcPickVolume(inst, entity, grp);
        Physics.SyncTransforms();
        return entity;
    }

    MonsterEntity SpawnMob(string prefabPath, Npcgrp grp, Vector3 position, float drawScale)
    {
        GameObject inst = InstantiatePrefab(prefabPath, position, Quaternion.identity);
        inst.transform.localScale = Vector3.one * drawScale;
        MonsterEntity entity = inst.GetComponentInChildren<MonsterEntity>(true)
            ?? inst.AddComponent<MonsterEntity>();
        entity.NpcData = new NpcData(new NpcName { Name = "mob" }, grp);
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
                { Id = 318500 + entity.GetInstanceID(), EntityType = EntityType.Monster, NpcId = grp.NpcId };
        EntitySpawnShared.EnsureEntityClickArea(inst);
        EntitySpawnShared.ApplyNpcPickVolume(inst, entity, grp);
        Physics.SyncTransforms();
        return entity;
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

    GameObject CreateGround(Vector3 position, Vector3 size, string layer) =>
        CreateSolid(position, size, layer);

    GameObject CreateSolid(Vector3 position, Vector3 size, string layerName)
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

    static Bounds TransformBounds(Transform root, Bounds local)
    {
        Vector3 c = local.center;
        Vector3 e = local.extents;
        Bounds world = default;
        bool any = false;
        for (int xi = -1; xi <= 1; xi += 2)
        {
            for (int yi = -1; yi <= 1; yi += 2)
            {
                for (int zi = -1; zi <= 1; zi += 2)
                {
                    Vector3 corner = root.TransformPoint(c + Vector3.Scale(e, new Vector3(xi, yi, zi)));
                    if (!any)
                    {
                        world = new Bounds(corner, Vector3.zero);
                        any = true;
                    }
                    else
                        world.Encapsulate(corner);
                }
            }
        }

        return world;
    }

    static Ray RayLookingAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        Assert.Greater(dir.sqrMagnitude, 1e-4f);
        return new Ray(from, dir.normalized);
    }

    void Resolve(Ray ray, out WorldPointerPick.Result pick)
    {
        WorldPointerPick.Resolve(ray, 200f, TestClickThroughMask, null, null, null, out pick);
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