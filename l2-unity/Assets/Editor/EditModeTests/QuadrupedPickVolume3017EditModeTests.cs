using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3017: Wait-pose mesh ∪ retail cylinder pick volumes for quadrupeds and elongated mobs.</summary>
public sealed class QuadrupedPickVolume3017EditModeTests
{
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string KeltirPrefab = "Assets/Resources/Data/Animations/LineageMonsters/keltir_m00/keltir_m00_npc.prefab";
    const string GremlinPrefab = "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";
    const string WolfWaitClip = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.ao_Wait.anim";
    const string KeltirWaitClip = "Assets/Resources/Data/Animations/LineageMonsters/keltir_m00/keltir_m00.ao_Wait.anim";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";

    const int WolfNpcId = 20120;
    const int KeltirNpcId = 20529;
    const int GremlinNpcId = 20001;

    readonly List<GameObject> _tearDown = new List<GameObject>();
    readonly List<GameObject> _worldRoots = new List<GameObject>();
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
                UnityEngine.Object.DestroyImmediate(_tearDown[i]);
        }

        for (int i = _worldRoots.Count - 1; i >= 0; i--)
        {
            if (_worldRoots[i] != null)
                UnityEngine.Object.DestroyImmediate(_worldRoots[i]);
        }

        _tearDown.Clear();
        _worldRoots.Clear();
        NpcPickVolumeBounds.ClearForTests();
        EntitySpawnShared.SetEditModeSpawnAnimationFallback(null);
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
            grp.CollisionRadius = r.Success ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            grp.CollisionHeight = h.Success ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }

    GameObject SpawnWithPickVolume(string prefabPath, Npcgrp grp, Quaternion rotation, float drawScale = 1f)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        GameObject instance = UnityEngine.Object.Instantiate(prefab, Vector3.zero, rotation);
        instance.SetActive(true);
        _tearDown.Add(instance);
        instance.transform.localScale = Vector3.one * drawScale;
        Entity entity = instance.GetComponentInChildren<Entity>(true) ?? instance.GetComponent<Entity>();
        if (entity == null)
            entity = instance.AddComponent<MonsterEntity>();
        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return instance;
    }

    static BoxCollider PickBox(GameObject go)
    {
        Transform area = go.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        return area.GetComponent<BoxCollider>();
    }

    static bool PickHits(GameObject go, Vector3 worldPoint, Vector3 direction)
    {
        Ray ray = new Ray(worldPoint - direction * 20f, direction);
        if (!Physics.Raycast(ray, out RaycastHit hit, 40f, LayerMask.GetMask("EntityClick"), QueryTriggerInteraction.Collide))
            return false;
        return hit.collider != null && hit.collider.transform.IsChildOf(go.transform);
    }

    static void SampleWaitToMid(GameObject go, string waitClipPath)
    {
        AnimationClip wait = AssetDatabase.LoadAssetAtPath<AnimationClip>(waitClipPath);
        Assert.IsNotNull(wait, waitClipPath);
        wait.SampleAnimation(go, wait.length * 0.5f);
        Physics.SyncTransforms();
    }

    static IEnumerable<Vector3> GridPointsOnLocalBounds(Bounds local, int perAxis)
    {
        Vector3 min = local.min;
        Vector3 max = local.max;
        for (int xi = 0; xi < perAxis; xi++)
        {
            float x = Mathf.Lerp(min.x, max.x, xi / (float)(perAxis - 1));
            for (int yi = 0; yi < perAxis; yi++)
            {
                float y = Mathf.Lerp(min.y, max.y, yi / (float)(perAxis - 1));
                for (int zi = 0; zi < perAxis; zi++)
                {
                    float z = Mathf.Lerp(min.z, max.z, zi / (float)(perAxis - 1));
                    yield return new Vector3(x, y, z);
                }
            }
        }
    }

    [Test]
    public void Wolf_Wait_pose_ray_grid_hits_EntityClick()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject wolf = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        SampleWaitToMid(wolf, WolfWaitClip);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(wolf, WolfNpcId, 8, out Bounds waitBody));
        Bounds pick = PickBox(wolf).bounds;
        int perAxis = 4;
        Vector3[] dirs = { Vector3.forward, Vector3.right, Vector3.up };
        foreach (Vector3 local in GridPointsOnLocalBounds(waitBody, perAxis))
        {
            Vector3 world = wolf.transform.TransformPoint(local);
            foreach (Vector3 dir in dirs)
            {
                Assert.IsTrue(PickHits(wolf, world, dir), "Wolf wait grid miss at local " + local + " dir " + dir);
            }
        }
    }

    [Test]
    public void Keltir_Wait_pose_ray_grid_hits_EntityClick()
    {
        Npcgrp grp = LoadNpcgrpRow(KeltirNpcId);
        GameObject keltir = SpawnWithPickVolume(KeltirPrefab, grp, Quaternion.identity);
        SampleWaitToMid(keltir, KeltirWaitClip);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(keltir, KeltirNpcId, 8, out Bounds waitBody));
        int perAxis = 4;
        foreach (Vector3 local in GridPointsOnLocalBounds(waitBody, perAxis))
        {
            Vector3 world = keltir.transform.TransformPoint(local);
            Assert.IsTrue(PickHits(keltir, world, Vector3.forward), "Keltir wait grid miss at " + local);
            Assert.IsTrue(PickHits(keltir, world, Vector3.right), "Keltir wait grid miss at " + local);
        }
    }

    [Test]
    public void Rays_outside_pick_box_do_not_hit()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject wolf = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        Bounds pickWorld = PickBox(wolf).bounds;
        Vector3 outside = pickWorld.max + new Vector3(0.5f, 0.5f, 0.5f);
        Assert.IsFalse(PickHits(wolf, outside, Vector3.down));
    }

    [Test]
    public void Heading_invariance_same_local_pick_box_at_0_45_90_degrees()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        BoxCollider box0 = PickBox(SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity));
        BoxCollider box45 = PickBox(SpawnWithPickVolume(WolfPrefab, grp, Quaternion.Euler(0f, 45f, 0f)));
        BoxCollider box90 = PickBox(SpawnWithPickVolume(WolfPrefab, grp, Quaternion.Euler(0f, 90f, 0f)));
        AssertVector3Near(box0.center, box45.center, 1e-3f);
        AssertVector3Near(box0.size, box45.size, 1e-3f);
        AssertVector3Near(box0.center, box90.center, 1e-3f);
        AssertVector3Near(box0.size, box90.size, 1e-3f);
    }

    [Test]
    public void Draw_scale_scales_pick_box_proportionally()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        var grpScaled = new Npcgrp
        {
            NpcId = grp.NpcId,
            ClassName = grp.ClassName,
            Mesh = grp.Mesh,
            CollisionRadius = grp.CollisionRadius,
            CollisionHeight = grp.CollisionHeight,
        };
        // Force a non-1 draw scale via Ue2NpcDrawScale substitute: scale root manually after pick path key.
        GameObject at1 = SpawnWithPickVolume(WolfPrefab, grpScaled, Quaternion.identity, 1f);
        Vector3 size1 = PickBox(at1).size;
        NpcPickVolumeBounds.ClearForTests();
        GameObject at2 = SpawnWithPickVolume(WolfPrefab, grpScaled, Quaternion.identity, 2f);
        Vector3 size2 = PickBox(at2).size;
        Assert.AreEqual(size1.x * 2f, size2.x, size1.x * 0.05f + 0.01f);
        Assert.AreEqual(size1.y * 2f, size2.y, size1.y * 0.05f + 0.01f);
        Assert.AreEqual(size1.z * 2f, size2.z, size1.z * 0.05f + 0.01f);
    }

    [Test]
    public void Humanoid_gremlin_wait_box_narrower_than_bind_pose()
    {
        Npcgrp grp = LoadNpcgrpRow(GremlinNpcId);
        GameObject gremlin = SpawnWithPickVolume(GremlinPrefab, grp, Quaternion.identity);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureBindPoseBodyBoundsLocal(gremlin, GremlinNpcId, out Bounds bind));
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(gremlin, GremlinNpcId, 8, out Bounds wait));
        Assert.Less(wait.size.x, bind.size.x * 0.92f, "Wait pose must be narrower than bind T-pose on X");
    }

    [Test]
    public void Two_mobs_side_by_side_ray_selects_correct_instance()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject left = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        left.transform.position = new Vector3(-1.5f, 0f, 0f);
        GameObject right = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        right.transform.position = new Vector3(1.5f, 0f, 0f);
        SampleWaitToMid(left, WolfWaitClip);
        SampleWaitToMid(right, WolfWaitClip);
        Physics.SyncTransforms();
        Vector3 leftBody = left.transform.TransformPoint(new Vector3(0f, 0.25f, 0f));
        Vector3 rightBody = right.transform.TransformPoint(new Vector3(0f, 0.25f, 0f));
        Ray leftRay = new Ray(leftBody + Vector3.back * 5f, Vector3.forward);
        Assert.IsTrue(Physics.Raycast(leftRay, out RaycastHit hitL, 20f, LayerMask.GetMask("EntityClick"), QueryTriggerInteraction.Collide));
        Assert.IsTrue(hitL.collider.transform.IsChildOf(left.transform));
        Ray rightRay = new Ray(rightBody + Vector3.back * 5f, Vector3.forward);
        Assert.IsTrue(Physics.Raycast(rightRay, out RaycastHit hitR, 20f, LayerMask.GetMask("EntityClick"), QueryTriggerInteraction.Collide));
        Assert.IsTrue(hitR.collider.transform.IsChildOf(right.transform));
    }

    [Test]
    public void Extra_vfx_renderer_does_not_change_cached_pick_bounds()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject wolf = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        Assert.IsTrue(NpcPickVolumeBounds.TryGetWaitPoseBodyBoundsLocal(wolf, WolfNpcId, grp, out Bounds before));
        var fx = new GameObject("fx_glow");
        fx.transform.SetParent(wolf.transform, false);
        fx.transform.localPosition = new Vector3(0f, 2f, 0f);
        fx.transform.localScale = Vector3.one * 3f;
        fx.AddComponent<ParticleSystem>();
        fx.AddComponent<ParticleSystemRenderer>();
        NpcPickVolumeBounds.ClearForTests();
        Assert.IsTrue(NpcPickVolumeBounds.TryGetWaitPoseBodyBoundsLocal(wolf, WolfNpcId, grp, out Bounds after));
        AssertVector3Near(before.center, after.center, 1e-3f);
        AssertVector3Near(before.size, after.size, 1e-3f);
    }

    [Test]
    public void MonsterSpawner_spawn_applies_wait_mesh_pick_volume()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WolfPrefab);
        var request = BuildSpawnRequest(grp, prefab, EntityType.Monster, 501);
        var world = new PickVolumeTestWorld();
        _worldRoots.Add(world.Root);
        var spawner = new MonsterSpawner(null, new NpcDecoService(new NpcDecoCatalog()), null);
        Entity entity = spawner.Spawn(request, world);
        Assert.IsNotNull(entity);
        _tearDown.Add(entity.gameObject);
        BoxCollider box = PickBox(entity.gameObject);
        Assert.Greater(box.size.y, grp.CollisionHeight * 2f * 1.05f, "MonsterSpawner pick box must exceed cylinder height alone");
    }

    [Test]
    public void NpcSpawner_spawn_applies_wait_mesh_pick_volume()
    {
        Npcgrp grp = LoadNpcgrpRow(KeltirNpcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeltirPrefab);
        var request = BuildSpawnRequest(grp, prefab, EntityType.NPC, 502);
        var world = new PickVolumeTestWorld();
        _worldRoots.Add(world.Root);
        var spawner = new NpcSpawner(null, null, new NpcDecoService(new NpcDecoCatalog()));
        Entity entity = spawner.Spawn(request, world);
        Assert.IsNotNull(entity);
        _tearDown.Add(entity.gameObject);
        BoxCollider box = PickBox(entity.gameObject);
        Assert.Greater(box.size.z, grp.CollisionRadius * 2f * 1.1f, "NpcSpawner pick box must extend along body length");
    }

    [Test]
    public void Wolf_and_Keltir_measured_Wait_bounds_logged_for_pr_body()
    {
        Npcgrp wolfGrp = LoadNpcgrpRow(WolfNpcId);
        GameObject wolf = SpawnWithPickVolume(WolfPrefab, wolfGrp, Quaternion.identity);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(wolf, WolfNpcId, 8, out Bounds wolfWait));
        Npcgrp keltirGrp = LoadNpcgrpRow(KeltirNpcId);
        GameObject keltir = SpawnWithPickVolume(KeltirPrefab, keltirGrp, Quaternion.identity);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(keltir, KeltirNpcId, 8, out Bounds keltirWait));
        TestContext.WriteLine(
            "Wolf Wait body local bounds size="
            + FormatVec(wolfWait.size) + " center=" + FormatVec(wolfWait.center));
        TestContext.WriteLine(
            "Keltir Wait body local bounds size="
            + FormatVec(keltirWait.size) + " center=" + FormatVec(keltirWait.center));
        Assert.Greater(wolfWait.size.y, wolfGrp.CollisionHeight * 2f);
        Assert.Greater(keltirWait.size.z, keltirGrp.CollisionRadius * 2f);
    }

    [Test]
    public void Wolf_walk_and_attack_pose_miss_vs_pick_box_reported()
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject wolf = SpawnWithPickVolume(WolfPrefab, grp, Quaternion.identity);
        Bounds pick = PickBox(wolf).bounds;
        ReportClipCoverage(wolf, "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.ao_Walk.anim", pick);
        ReportClipCoverage(wolf, "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.ao_atk01.anim", pick);
    }

    static void ReportClipCoverage(GameObject go, string clipPath, Bounds pickWorld)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        Assert.IsNotNull(clip, clipPath);
        Assert.IsTrue(NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(go, 0, 4, out Bounds _));
        int samples = 6;
        float maxMiss = 0f;
        for (int i = 0; i <= samples; i++)
        {
            clip.SampleAnimation(go, clip.length * i / samples);
            Physics.SyncTransforms();
            Renderer[] bodies = NpcPickVolumeBounds.CollectBodyRenderers(go);
            foreach (Renderer r in bodies)
            {
                Vector3 p = r.bounds.center;
                if (pickWorld.Contains(p))
                    continue;
                float miss = Vector3.Distance(pickWorld.ClosestPoint(p), p);
                if (miss > maxMiss)
                    maxMiss = miss;
            }
        }

        TestContext.WriteLine(Path.GetFileNameWithoutExtension(clipPath) + " max body-center miss outside pick box: " + maxMiss.ToString("F3", CultureInfo.InvariantCulture) + "m");
    }

    static void AssertVector3Near(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.AreEqual(expected.x, actual.x, tolerance);
        Assert.AreEqual(expected.y, actual.y, tolerance);
        Assert.AreEqual(expected.z, actual.z, tolerance);
    }

    static string FormatVec(Vector3 v) =>
        "(" + v.x.ToString("F3", CultureInfo.InvariantCulture) + ", "
        + v.y.ToString("F3", CultureInfo.InvariantCulture) + ", "
        + v.z.ToString("F3", CultureInfo.InvariantCulture) + ")";

    static NpcSpawnRequest BuildSpawnRequest(Npcgrp grp, GameObject prefab, EntityType type, int objectId)
    {
        return new NpcSpawnRequest
        {
            Identity = new EntityIdentity
            {
                Id = objectId,
                NpcId = grp.NpcId,
                EntityType = type,
                Position = Vector3.zero,
                Heading = Quaternion.identity,
            },
            Npcgrp = grp,
            NpcName = new NpcName { Name = "pick_test" },
            Prefab = prefab,
            Stats = new Stats { Level = 1, MaxHp = 100 },
            Status = new NpcStatusInterlude(),
        };
    }

    sealed class PickVolumeTestWorld : IWorldSpawnRegistration
    {
        public GameObject Root { get; }

        public PickVolumeTestWorld()
        {
            Root = new GameObject("pick_test_world");
            var _root = Root;
            Npcs = new GameObject("npcs").transform;
            Monsters = new GameObject("monsters").transform;
            Npcs.SetParent(_root.transform, false);
            Monsters.SetParent(_root.transform, false);
        }

        public Transform NpcsContainer => Npcs;
        public Transform MonstersContainer => Monsters;
        Transform Npcs { get; }
        Transform Monsters { get; }

        public Transform UsersContainer => null;
        public Transform ItemsContainer => null;
        public bool OfflineMode => true;
        public float GetGroundHeight(Vector3 pos) => 0f;
        public bool ContainsNpc(int id) => false;
        public void RegisterSpawnAnimation(int objectId, ISpawnAnimator animator, IWorldEntity entity) { }
        public void RegisterPlayer(IWorldEntity player) { }
        public void RegisterUser(IWorldEntity user) { }
        public void RegisterNpc(IWorldEntity npc) { }
        public void RegisterItem(IWorldEntity item) { }
    }
}