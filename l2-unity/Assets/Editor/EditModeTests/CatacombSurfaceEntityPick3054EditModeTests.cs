using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3054 PR A: mouse-ray blocker vs EntityClick / drops.</summary>
public sealed class CatacombSurfaceEntityPick3054EditModeTests
{
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string LilimKnightPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters2/lilim_knight_m00/lilim_knight_m00_npc.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";
    const int WolfNpcId = 20120;
    const int LilimCourtKnightNpcId = 21186;
    // Matches Game.unity World._clickThroughMask (includes StaticMeshMoveOnly).
    static readonly LayerMask TestClickThroughMask = 33577590;

    readonly List<GameObject> _tearDown = new List<GameObject>();
    ItemDropPicker _dropPicker;

    [SetUp]
    public void SetUp()
    {
        _dropPicker = new ItemDropPicker(new ItemDropLayerService());
        NpcPickVolumeBounds.ClearForTests();
        EntitySpawnShared.SetEditModeSpawnAnimationFallback(new AnimationManager());
    }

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
        EntitySpawnShared.SetEditModeSpawnAnimationFallback(null);
    }

    [Test]
    public void Surface_click_above_lilim_with_retail_pick_volume_chooses_move()
    {
        LogAssert.Expect(LogType.Error, new Regex("\\[NpcPickVolume\\] distorted rig mesh=LineageMonsters2\\.lilim_knight_m00"));
        GameObject root = NewRoot("lilim_retail_pick_underground");
        CreateGround(root.transform, new Vector3(0f, 0f, 0f), new Vector3(20f, 0.5f, 20f), "Terrain");
        MonsterEntity mob = SpawnLilimCourtKnight(new Vector3(0f, -18f, 0f));
        Transform area = NpcPickVolumeLifeSync.ResolvePawnRootForEntity(mob).transform.Find(EntitySpawnShared.ClickAreaName);
        var pickBox = area != null ? area.GetComponent<BoxCollider>() : null;
        Assert.IsNotNull(pickBox);
        Assert.Less(pickBox.bounds.size.y, 6f, "retail cylinder pick must not stretch to the surface");

        Ray ray = RayLookingAt(new Vector3(0f, 18f, -10f), new Vector3(0f, 0f, 0f));
        Physics.SyncTransforms();
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Move, pick.PickKind);
    }

    [Test]
    public void Brush_surface_above_underground_mob_chooses_move()
    {
        GameObject root = NewRoot("brush_surface_over_underground");
        CreateGround(root.transform, new Vector3(0f, 0f, 0f), new Vector3(20f, 0.5f, 20f), "Brush");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, -12f, 0f));
        StretchPickVolumeVertical(NpcPickVolumeLifeSync.ResolvePawnRootForEntity(mob), 30f);

        Ray ray = RayLookingAt(new Vector3(0f, 18f, -10f), new Vector3(0f, 0f, 0f));
        Physics.SyncTransforms();
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Move, pick.PickKind);
    }

    [Test]
    public void Surface_click_above_underground_mob_chooses_move()
    {
        GameObject root = NewRoot("surface_over_underground");
        CreateGround(root.transform, new Vector3(0f, 0f, 0f), new Vector3(20f, 0.5f, 20f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, -12f, 0f));
        StretchPickVolumeVertical(NpcPickVolumeLifeSync.ResolvePawnRootForEntity(mob), 30f);

        Ray ray = RayLookingAt(new Vector3(0f, 18f, -10f), new Vector3(0f, 0f, 0f));
        Physics.SyncTransforms();

        Assert.IsTrue(
            EntityPick.TryPick(ray, 200f, out Entity _, out _),
            "precondition: legacy EntityPick still hits the underground mob (fails on dev click path)");

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Move, pick.PickKind, "surface must move, not target mob under terrain");
    }

    [Test]
    public void Occluded_entity_behind_static_wall_is_not_pickable()
    {
        GameObject root = NewRoot("wall_occlusion");
        CreateGround(root.transform, Vector3.zero, new Vector3(20f, 0.5f, 20f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, 0f, 6f));
        CreateSolid(root.transform, new Vector3(0f, 1.2f, 3f), new Vector3(4f, 2.4f, 0.4f), "StaticMeshBuildings");

        Ray ray = RayLookingAt(new Vector3(0f, 1.4f, -6f), new Vector3(0f, 1.2f, 6f));
        Physics.SyncTransforms();

        Assert.IsTrue(EntityPick.TryPick(ray, 200f, out _, out _), "precondition: entity ray reaches mob without arbitration");
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
    }

    [Test]
    public void Mob_visible_through_terrain_hole_can_be_selected()
    {
        GameObject root = NewRoot("hole_select");
        CreateGround(root.transform, new Vector3(-4f, 0f, 0f), new Vector3(8f, 0.5f, 10f), "Terrain");
        CreateGround(root.transform, new Vector3(4f, 0f, 0f), new Vector3(8f, 0.5f, 10f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, 0f, 5f));

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -4f), mob.transform.position + Vector3.up * 0.8f);
        Physics.SyncTransforms();

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(mob, pick.Entity);
    }

    [Test]
    public void Mob_on_bridge_stairs_and_flying_can_be_selected()
    {
        GameObject root = NewRoot("elevated_mobs");
        CreateGround(root.transform, Vector3.zero, new Vector3(40f, 0.5f, 40f), "Terrain");

        MonsterEntity bridge = SpawnWolf(new Vector3(-8f, 5f, 0f));
        CreateSolid(root.transform, new Vector3(-8f, 4.8f, 0f), new Vector3(4f, 0.4f, 8f), "AllowWalk");

        MonsterEntity stairs = SpawnWolf(new Vector3(0f, 2f, 0f));
        CreateSolid(root.transform, new Vector3(0f, 1f, -2f), new Vector3(3f, 0.4f, 3f), "StaticMesh");
        CreateSolid(root.transform, new Vector3(0f, 2f, -0.5f), new Vector3(3f, 0.4f, 3f), "StaticMesh");

        MonsterEntity flying = SpawnWolf(new Vector3(8f, 12f, 0f));

        Physics.SyncTransforms();

        AssertMobPickable(RayLookingAt(new Vector3(-8f, 7f, -6f), bridge.transform.position), bridge);
        AssertMobPickable(RayLookingAt(new Vector3(0f, 5f, -8f), stairs.transform.position), stairs);
        AssertMobPickable(RayLookingAt(new Vector3(8f, 14f, -6f), flying.transform.position), flying);
    }

    [Test]
    public void Catacomb_floor_player_and_mob_both_pickable()
    {
        GameObject root = NewRoot("catacomb_interior");
        CreateGround(root.transform, new Vector3(0f, -18f, 0f), new Vector3(20f, 0.5f, 20f), "Brush");
        MonsterEntity mob = SpawnWolf(new Vector3(2f, -18f, 3f));

        Ray ray = RayLookingAt(new Vector3(0f, -16f, -6f), mob.transform.position + Vector3.up);
        Physics.SyncTransforms();

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(mob, pick.Entity);
    }

    [Test]
    public void Mob_behind_foliage_or_invisible_collider_can_be_selected()
    {
        GameObject root = NewRoot("non_blocking_volumes");
        CreateGround(root.transform, Vector3.zero, new Vector3(20f, 0.5f, 20f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, 0f, 6f));

        var foliage = CreateSolid(root.transform, new Vector3(0f, 1f, 3.5f), new Vector3(3f, 2f, 0.2f), "Deco");
        foliage.isTrigger = true;

        // Obstacle layer is click-through for move and excluded from WorldPointerBlockerMask (invisible volumes).
        CreateSolid(root.transform, new Vector3(0.2f, 1f, 4f), new Vector3(2f, 2f, 0.2f), "Obstacle");

        Ray ray = RayLookingAt(new Vector3(0f, 1.2f, -4f), mob.transform.position + Vector3.up * 0.6f);
        Physics.SyncTransforms();

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(mob, pick.Entity);
    }

    [Test]
    public void Merchant_visible_upper_body_over_counter_can_be_selected()
    {
        GameObject root = NewRoot("merchant_counter");
        CreateGround(root.transform, Vector3.zero, new Vector3(10f, 0.5f, 10f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, 0f, 4f));
        StretchPickVolumeVertical(NpcPickVolumeLifeSync.ResolvePawnRootForEntity(mob), 2.6f);
        CreateSolid(root.transform, new Vector3(0f, 0.6f, 2.8f), new Vector3(4f, 1.2f, 0.5f), "StaticMeshBuildings");

        Vector3 head = mob.transform.position + new Vector3(0f, 2f, 0f);
        Ray ray = RayLookingAt(new Vector3(0f, 1.8f, -3f), head);
        Physics.SyncTransforms();

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(mob, pick.Entity);
    }

    [Test]
    public void Underground_item_click_on_surface_moves()
    {
        GameObject root = NewRoot("underground_item");
        CreateGround(root.transform, Vector3.zero, new Vector3(20f, 0.5f, 20f), "Terrain");

        Ray ray = RayLookingAt(new Vector3(0f, 16f, -8f), new Vector3(0f, 0f, 0f));
        Vector3 undergroundOnRay = PointOnRayAtWorldY(ray, -10f);
        ItemEntity drop = SpawnDrop(undergroundOnRay);

        Physics.SyncTransforms();

        Assert.IsTrue(
            _dropPicker.TryPick(ray, 200f, null, out ItemEntity raw, out _) && raw == drop,
            "precondition: drop picker finds underground item");

        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Move, pick.PickKind);
    }

    [Test]
    public void Flat_corpse_on_slope_within_epsilon_is_pickable()
    {
        GameObject root = NewRoot("corpse_slope");
        var ground = CreateGround(root.transform, new Vector3(0f, 0f, 0f), new Vector3(12f, 0.5f, 12f), "Terrain");
        ground.transform.rotation = Quaternion.Euler(0f, 0f, 12f);

        MonsterEntity wolf = SpawnWolf(Vector3.zero);
        wolf.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(wolf);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 4f, -5f), wolf.transform.position + Vector3.up * 0.05f);
        Physics.SyncTransforms();

        Resolve(ray, shiftHeldForDeadEntityPick: true, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(wolf, pick.Entity);
        if (pick.HasBlocker)
        {
            float slack = pick.EntityAlongRay - pick.BlockerAlongRay;
            Assert.LessOrEqual(slack, WorldPointerPick.BlockerClearanceMeters + 0.01f, "corpse uses ε clearance on slopes");
        }
    }

    [Test]
    public void Cursor_and_click_resolve_same_kind_at_same_ray()
    {
        GameObject root = NewRoot("cursor_parity");
        CreateGround(root.transform, Vector3.zero, new Vector3(20f, 0.5f, 20f), "Terrain");
        MonsterEntity mob = SpawnWolf(new Vector3(0f, 0f, 4f));

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -4f), mob.transform.position);
        Physics.SyncTransforms();

        Resolve(ray, out WorldPointerPick.Result a);
        Resolve(ray, out WorldPointerPick.Result b);
        Assert.AreEqual(a.PickKind, b.PickKind);
        Assert.AreSame(a.Entity, b.Entity);
        Assert.AreSame(a.Drop, b.Drop);
    }

    void AssertMobPickable(Ray ray, MonsterEntity expected)
    {
        Resolve(ray, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind, "mob " + expected.name);
        Assert.AreSame(expected, pick.Entity);
    }

    void Resolve(Ray ray, out WorldPointerPick.Result pick) =>
        Resolve(ray, null, out pick);

    void Resolve(Ray ray, bool? shiftHeldForDeadEntityPick, out WorldPointerPick.Result pick)
    {
        WorldPointerPick.Resolve(
            ray,
            200f,
            TestClickThroughMask,
            _dropPicker,
            null,
            null,
            shiftHeldForDeadEntityPick,
            out pick);
    }

    GameObject NewRoot(string name)
    {
        var root = new GameObject(name);
        _tearDown.Add(root);
        return root;
    }

    static Ray RayLookingAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        Assert.Greater(dir.sqrMagnitude, 1e-4f);
        return new Ray(from, dir.normalized);
    }

    static Vector3 PointOnRayAtWorldY(Ray ray, float worldY)
    {
        Assert.Greater(Mathf.Abs(ray.direction.y), 1e-4f, "ray must cross horizontal plane y=" + worldY);
        float t = (worldY - ray.origin.y) / ray.direction.y;
        Assert.GreaterOrEqual(t, 0f, "plane y=" + worldY + " is behind ray origin");
        return ray.origin + ray.direction * t;
    }

    static Collider CreateSolid(Transform parent, Vector3 position, Vector3 size, string layerName)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = size;
        go.layer = LayerOrFail(layerName);
        return go.GetComponent<Collider>();
    }

    static Collider CreateGround(Transform parent, Vector3 position, Vector3 size, string layerName) =>
        CreateSolid(parent, position, size, layerName);

    static int LayerOrFail(string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        Assert.GreaterOrEqual(layer, 0, "missing layer " + layerName);
        return layer;
    }

    static void StretchPickVolumeVertical(GameObject mobRoot, float heightMeters)
    {
        Assert.IsNotNull(mobRoot, "mob pawn root");
        Transform area = mobRoot.transform.Find(EntitySpawnShared.ClickAreaName);
        if (area == null)
        {
            foreach (Transform child in mobRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child != null && child.name.IndexOf(EntitySpawnShared.ClickAreaName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    area = child;
                    break;
                }
            }
        }
        Assert.IsNotNull(area, "click_area missing");
        var box = area.GetComponent<BoxCollider>();
        Assert.IsNotNull(box);
        box.center = new Vector3(0f, heightMeters * 0.5f, 0f);
        box.size = new Vector3(1.5f, heightMeters, 1.5f);
    }

    ItemEntity SpawnDrop(Vector3 position)
    {
        var go = new GameObject("test_drop");
        go.transform.position = position;
        go.layer = LayerOrFail("DropItem");
        var col = go.AddComponent<SphereCollider>();
        col.radius = 0.35f;
        var entity = go.AddComponent<ItemEntity>();
        _tearDown.Add(go);
        return entity;
    }

    MonsterEntity SpawnLilimCourtKnight(Vector3 position)
    {
        Npcgrp grp = LoadNpcgrpRow(LilimCourtKnightNpcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LilimKnightPrefab);
        Assert.IsNotNull(prefab, LilimKnightPrefab);
        GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity);
        instance.SetActive(true);
        _tearDown.Add(instance);

        MonsterEntity entity = instance.GetComponent<MonsterEntity>();
        Assert.IsNotNull(entity, LilimKnightPrefab);
        entity.NpcData = new NpcData(new NpcName { Name = "Lilim Court Knight" }, grp);
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
            {
                Id = 305412 + entity.GetInstanceID(),
                EntityType = EntityType.Monster,
                NpcId = LilimCourtKnightNpcId,
            };

        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return entity;
    }

    MonsterEntity SpawnWolf(Vector3 position)
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WolfPrefab);
        Assert.IsNotNull(prefab, WolfPrefab);
        GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity);
        instance.SetActive(true);
        _tearDown.Add(instance);

        MonsterEntity entity = EntitySpawnShared.FindOnPrefab<MonsterEntity>(instance);
        if (entity == null)
        {
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            GameObject host = animator != null ? animator.gameObject : instance;
            entity = host.GetComponent<MonsterEntity>();
            if (entity == null)
                entity = host.AddComponent<MonsterEntity>();
        }
        entity.NpcData = new NpcData(new NpcName { Name = "Wolf" }, grp);
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
                { Id = 305400 + entity.GetInstanceID(), EntityType = EntityType.Monster, NpcId = WolfNpcId };

        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return entity;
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