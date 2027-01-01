using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3285: dead entity pointer pick requires Shift (Interlude corpse targeting).</summary>
public sealed class DeadEntityPointerPick3285EditModeTests
{
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string GuardPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_guard_MElf_m00/a_guard_MElf_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";
    const int WolfNpcId = 20120;
    const int KendellNpcId = 30218;

    static readonly LayerMask TestClickThroughMask = 33577590;

    readonly List<GameObject> _tearDown = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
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
    public void Plain_click_skips_dead_mob_and_hits_living_mob_behind()
    {
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f));
        MonsterEntity front = SpawnWolf(new Vector3(0f, 0f, 0f));
        MonsterEntity back = SpawnWolf(new Vector3(0f, 0f, 8f));
        front.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(front);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 1.2f, -6f), back.transform.position + Vector3.up * 0.8f);
        Resolve(ray, shiftHeld: false, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(back, pick.Entity);
    }

    [Test]
    public void Shift_click_targets_dead_mob_in_front()
    {
        CreateGround(Vector3.zero, new Vector3(20f, 0.5f, 20f));
        MonsterEntity corpse = SpawnWolf(Vector3.zero);
        MonsterEntity back = SpawnWolf(new Vector3(0f, 0f, 8f));
        corpse.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(corpse);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 0.5f, -5f), corpse.transform.position + Vector3.up * 0.15f);
        Resolve(ray, shiftHeld: true, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(corpse, pick.Entity);
    }

    [Test]
    public void Plain_click_over_dead_mob_alone_resolves_move_not_entity()
    {
        CreateGround(Vector3.zero, new Vector3(20f, 0.5f, 20f));
        MonsterEntity corpse = SpawnWolf(Vector3.zero);
        corpse.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(corpse);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -5f), corpse.transform.position + Vector3.up * 0.1f);
        Resolve(ray, shiftHeld: false, out WorldPointerPick.Result pick);
        Assert.AreNotEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.IsNull(pick.Entity);
    }

    [Test]
    public void Plain_click_skips_dead_npc_and_hits_living_npc_behind()
    {
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f));
        NpcEntity front = SpawnNpc(GuardPrefab, KendellNpcId, Vector3.zero);
        NpcEntity back = SpawnNpc(GuardPrefab, KendellNpcId, new Vector3(0f, 0f, 8f));
        front.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(front);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 1.5f, -6f), back.transform.position + Vector3.up * 1f);
        Resolve(ray, shiftHeld: false, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(back, pick.Entity);
    }

    [Test]
    public void Shift_click_targets_dead_npc()
    {
        CreateGround(Vector3.zero, new Vector3(20f, 0.5f, 20f));
        NpcEntity corpse = SpawnNpc(GuardPrefab, KendellNpcId, Vector3.zero);
        corpse.SetDead(true);
        NpcPickVolumeLifeSync.SyncForEntity(corpse);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -6f), corpse.transform.position + Vector3.up * 1f);
        Resolve(ray, shiftHeld: true, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(corpse, pick.Entity);
    }

    [Test]
    public void Plain_click_skips_dead_player_and_hits_living_mob_behind()
    {
        CreateGround(Vector3.zero, new Vector3(30f, 0.5f, 30f));
        PlayerEntity corpse = SpawnPlayer(new Vector3(0f, 0f, 0f));
        MonsterEntity back = SpawnWolf(new Vector3(0f, 0f, 6f));
        corpse.SetDead(true);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 1.2f, -5f), back.transform.position + Vector3.up * 0.6f);
        Resolve(ray, shiftHeld: false, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(back, pick.Entity);
    }

    [Test]
    public void Shift_click_targets_dead_player()
    {
        CreateGround(Vector3.zero, new Vector3(20f, 0.5f, 20f));
        PlayerEntity corpse = SpawnPlayer(Vector3.zero);
        corpse.SetDead(true);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -5f), corpse.transform.position + Vector3.up * 0.9f);
        Resolve(ray, shiftHeld: true, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(corpse, pick.Entity);
    }

    [Test]
    public void Living_mob_pick_unchanged_without_shift()
    {
        CreateGround(Vector3.zero, new Vector3(20f, 0.5f, 20f));
        MonsterEntity mob = SpawnWolf(Vector3.zero);
        Physics.SyncTransforms();

        Ray ray = RayLookingAt(new Vector3(0f, 2f, -5f), mob.transform.position + Vector3.up * 0.8f);
        Resolve(ray, shiftHeld: false, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind);
        Assert.AreSame(mob, pick.Entity);

        Resolve(ray, shiftHeld: true, out WorldPointerPick.Result pickShift);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pickShift.PickKind);
        Assert.AreSame(mob, pickShift.Entity);
    }

    static void Resolve(Ray ray, bool shiftHeld, out WorldPointerPick.Result pick)
    {
        WorldPointerPick.Resolve(
            ray,
            200f,
            TestClickThroughMask,
            null,
            null,
            null,
            shiftHeld,
            out pick);
    }

    static Ray RayLookingAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        Assert.Greater(dir.sqrMagnitude, 1e-4f);
        return new Ray(from, dir.normalized);
    }

    void CreateGround(Vector3 position, Vector3 size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.position = position;
        go.transform.localScale = size;
        go.layer = LayerOrFail("Terrain");
        _tearDown.Add(go);
    }

    PlayerEntity SpawnPlayer(Vector3 position)
    {
        var go = new GameObject("player_corpse_test");
        go.transform.position = position;
        _tearDown.Add(go);

        int entityClick = LayerOrFail("EntityClick");
        var area = new GameObject(EntitySpawnShared.ClickAreaName);
        area.transform.SetParent(go.transform, false);
        area.layer = entityClick;
        var box = area.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.9f, 0f);
        box.size = new Vector3(0.8f, 1.8f, 0.8f);

        var entity = go.AddComponent<PlayerEntity>();
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
                { Id = 328500 + entity.GetInstanceID(), EntityType = EntityType.Player, NpcId = 0 };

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
        EnsureRuntime(entity, EntityType.Monster, WolfNpcId);
        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return entity;
    }

    NpcEntity SpawnNpc(string prefabPath, int npcId, Vector3 position)
    {
        Npcgrp grp = LoadNpcgrpRow(npcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity);
        instance.SetActive(true);
        _tearDown.Add(instance);

        NpcEntity entity = EntitySpawnShared.FindOnPrefab<NpcEntity>(instance);
        if (entity == null)
        {
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            GameObject host = animator != null ? animator.gameObject : instance;
            entity = host.GetComponent<NpcEntity>();
            if (entity == null)
                entity = host.AddComponent<NpcEntity>();
        }

        entity.NpcData = new NpcData(new NpcName { Name = "Npc" }, grp);
        EnsureRuntime(entity, EntityType.Npc, npcId);
        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return entity;
    }

    static void EnsureRuntime(Entity entity, EntityType entityType, int npcId)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity
                { Id = 328500 + entity.GetInstanceID(), EntityType = entityType, NpcId = npcId };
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