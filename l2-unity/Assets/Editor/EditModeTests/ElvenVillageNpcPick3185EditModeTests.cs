using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3185: Sentinel Kendell (30218) picking on shipped Elven Village <c>21_19</c> walk surfaces
/// (Brushes + StaticMeshes), not synthetic cubes alone.
/// </summary>
public sealed class ElvenVillageNpcPick3185EditModeTests
{
    const string TileId = "21_19";
    const string BrushesPath = "Assets/Resources/Data/Maps/21_19/Brushes.prefab";
    const string StaticMeshesPath = "Assets/Resources/Data/Maps/21_19/StaticMeshes.prefab";
    const string GuardPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_guard_MElf_m00/a_guard_MElf_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";

    const int KendellNpcId = 30218;

    /// <summary>Retail spawn from quest/catalog (Skirmish with the Orcs / Sentinel Kendell).</summary>
    static readonly Vector3 KendellSpawnL2 = new Vector3(47595f, 51569f, -2996f);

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
    public void Kendell_spawn_on_21_19_tile_has_walkable_geometry_at_retail_height()
    {
        InstantiateTilePhysics();
        Vector3 retailUnity = VectorUtils.ConvertPosToUnity(KendellSpawnL2);
        Assert.IsTrue(
            WorldPlacement.HasAnyWalkableHit(retailUnity),
            "Kendell retail XZ must hit walkable Brushes/StaticMeshes on 21_19");
        Vector3 resolved = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);
        Assert.AreEqual(retailUnity.y, resolved.y, 0.12f,
            "NpcSpawn resolve must keep retail floor at Kendell post, not snap to foliage/decks above");
    }

    [Test]
    public void Kendell_legs_torso_head_pick_on_shipped_plaza_static_meshes()
    {
        InstantiateTilePhysics();
        NpcEntity kendell = SpawnKendellAtResolvedSpawn();
        ApplySpawnVisualsAndPick(kendell);

        Vector3 from = kendell.transform.position + new Vector3(-10f, 4.5f, -12f);
        AssertBodyZonesPickEntity(kendell, from);

        Vector3 elevated = kendell.transform.position + new Vector3(8f, 6f, -14f);
        AssertBodyZonesPickEntity(kendell, elevated);
    }

    [Test]
    public void Kendell_plaza_floor_under_feet_does_not_occlude_entity_pick()
    {
        InstantiateTilePhysics();
        NpcEntity kendell = SpawnKendellAtResolvedSpawn();
        ApplySpawnVisualsAndPick(kendell);
        Physics.SyncTransforms();

        BoxCollider pick = PickBox(kendell.gameObject);
        Vector3 leg = new Vector3(pick.bounds.center.x, pick.bounds.min.y + 0.12f, pick.bounds.center.z);
        Ray ray = RayLookingAt(kendell.transform.position + new Vector3(-6f, 2.5f, -8f), leg);

        Assert.IsTrue(
            WorldPointerBlockerMask.TryGetMask(out LayerMask blockerMask),
            "WorldPointerBlockerMask must be configured");
        Assert.IsTrue(
            Physics.Raycast(ray, out RaycastHit walkHit, 40f, blockerMask, QueryTriggerInteraction.Ignore),
            "expected plaza walk collider along pick ray");

        Assert.IsFalse(
            WorldPointerFootBlockerPolicy.IsIgnorableFootAdjacentWalkBlocker(walkHit, kendell),
            "plaza deck under Kendell feet must not count as LOS blocker when ray comes from above");
        AssertResolveEntity(ray, kendell);
    }

    [Test]
    public void Move_only_elf_tree_shell_does_not_block_entity_blocker_mask()
    {
        Assert.IsTrue(WorldPointerBlockerMask.TryGetMask(out LayerMask mask));
        int moveOnly = L2InterludePhysicsLayers.Bit(L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        Assert.AreNotEqual(0, moveOnly);
        Assert.AreEqual(0, mask.value & moveOnly,
            "Move-only foliage/trunk shells must not occlude NPC entity picking (#3237 / #3185)");
    }

    NpcEntity SpawnKendellAtResolvedSpawn()
    {
        Vector3 retailUnity = VectorUtils.ConvertPosToUnity(KendellSpawnL2);
        Vector3 spawnPos = WorldPlacement.Resolve(WorldPlacement.PlacementKind.NpcSpawn, retailUnity);
        Npcgrp grp = LoadNpcgrpRow(KendellNpcId);
        GameObject inst = InstantiatePrefab(GuardPrefab, spawnPos, Quaternion.identity);
        EntitySpawnShared.ApplyNpcClassDrawScale(inst, grp);
        NpcEntity entity = inst.GetComponentInChildren<NpcEntity>(true);
        entity.NpcData = new NpcData(new NpcName { Name = "Kendell" }, grp);
        if (entity.Identity == null)
        {
            entity.Identity = new EntityIdentity
            {
                Id = 318500 + entity.GetInstanceID(),
                EntityType = EntityType.NPC,
                NpcId = KendellNpcId,
            };
        }

        EntitySpawnShared.EnsureEntityClickArea(inst);
        return entity;
    }

    static void ApplySpawnVisualsAndPick(NpcEntity npc)
    {
        GameObject go = npc.gameObject;
        NpcSpawnVisualGrounding.TryApply(go, out _);
        NpcSpawnVisualGrounding.ReapplyAfterAnimation(go);
        EntitySpawnShared.RefreshNpcPickVolumeAfterSpawnVisuals(go, npc);
        Physics.SyncTransforms();
    }

    void InstantiateTilePhysics()
    {
        GameObject brushes = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPath);
        GameObject staticMeshes = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(brushes, BrushesPath);
        Assert.IsNotNull(staticMeshes, StaticMeshesPath);
        Track(Object.Instantiate(brushes));
        Track(Object.Instantiate(staticMeshes));
        Physics.SyncTransforms();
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
        WorldPointerPick.Resolve(ray, 200f, TestClickThroughMask, null, null, null, out WorldPointerPick.Result pick);
        Assert.AreEqual(WorldPointerPick.Kind.Entity, pick.PickKind, ray.ToString());
        Assert.AreSame(expected, pick.Entity);
    }

    GameObject InstantiatePrefab(string path, Vector3 position, Quaternion rotation)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        GameObject inst = Object.Instantiate(prefab, position, rotation);
        inst.SetActive(true);
        Track(inst);
        return inst;
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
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

    static Ray RayLookingAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        Assert.Greater(dir.sqrMagnitude, 1e-4f);
        return new Ray(from, dir.normalized);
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