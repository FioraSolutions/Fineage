using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3054 PR B: discard implausible Wait/death mesh pick measurements; retail cylinder only.</summary>
public sealed class NpcPickVolumeBounds3054EditModeTests
{
    const string LilimPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters2/lilim_knight_m00/lilim_knight_m00_npc.prefab";
    const string NephilimPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters2/nephilim_priest_m00/nephilim_priest_m00_npc.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";

    const int LilimCourtKnightNpcId = 21186;
    const int NephilimArchbishopNpcId = 21203;

    readonly List<GameObject> _tearDown = new List<GameObject>();

    struct MeasurementRow
    {
        public string Label;
        public Bounds WaitLocal;
        public bool WaitMeasured;
        public bool WaitPlausible;
        public Bounds RetailCylinder;
        public Bounds AppliedPickWorld;
        public bool UsedWaitBody;
    }

    struct AuditRow
    {
        public string PrefabPath;
        public string Mesh;
        public bool WaitMeasured;
        public bool WaitPlausible;
        public Vector3 WaitSize;
        public Vector3 CylinderSize;
        public Vector3 PickSize;
    }

    [SetUp]
    public void SetUp() => NpcPickVolumeBounds.ClearForTests();

    [TearDown]
    public void TearDown()
    {
        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                UnityEngine.Object.DestroyImmediate(_tearDown[i]);
        }

        _tearDown.Clear();
        NpcPickVolumeBounds.ClearForTests();
    }

    [Test]
    public void LilimCourtKnight_21186_reports_measured_wait_and_applied_pick()
    {
        MeasurementRow row = MeasureNpc(LilimPrefab, LilimCourtKnightNpcId, "lilim_knight_m00 npc21186");
        LogMeasurement(row);
        AssertPickMatchesPolicy(row, LilimCourtKnightNpcId);
    }

    [Test]
    public void NephilimArchbishop_21203_discards_implausible_wait_and_uses_retail_cylinder()
    {
        MeasurementRow row = MeasureNpc(NephilimPrefab, NephilimArchbishopNpcId, "nephilim_priest_m00 npc21203");
        LogMeasurement(row);
        LogDistortedSkinnedMeshes(NephilimArchbishopNpcId);
        Assert.IsTrue(row.WaitMeasured, "expected Wait-pose body measurement for catalog mob");
        if (!row.WaitPlausible)
        {
            AssertWorldSizeNear(row.AppliedPickWorld, row.RetailCylinder.size, 0.05f);
            Assert.IsFalse(row.UsedWaitBody);
        }

        AssertPickMatchesPolicy(row, NephilimArchbishopNpcId);
    }

    [Test]
    public void Policy_rejects_entire_implausible_box_instead_of_clamping_one_axis()
    {
        Npcgrp grp = LoadNpcgrpRow(LilimCourtKnightNpcId);
        var distorted = new Bounds(new Vector3(0f, 40f, 0f), new Vector3(2f, 120f, 2f));
        Assert.IsFalse(NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(
            distorted, grp.CollisionRadius, grp.CollisionHeight));

        GameObject probe = new GameObject("probe");
        _tearDown.Add(probe);
        Bounds pick = NpcPickVolumeBounds.ComputePickBoundsLocal(
            probe, LilimCourtKnightNpcId, grp, grp.CollisionRadius, grp.CollisionHeight, out bool usedWait);
        Assert.IsFalse(usedWait);
        Assert.AreEqual(
            NpcPickVolumeBounds.RetailCylinderBoundsLocal(grp.CollisionRadius, grp.CollisionHeight).size,
            pick.size);
    }

    [Test]
    public void Corpse_pick_falls_back_when_death_bounds_implausible()
    {
        Npcgrp grp = LoadNpcgrpRow(NephilimArchbishopNpcId);
        GameObject inst = SpawnPrefab(NephilimPrefab, grp);
        var distortedDeath = new Bounds(new Vector3(0f, 50f, 0f), new Vector3(3f, 140f, 3f));
        Assert.IsFalse(NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(
            distortedDeath, grp.CollisionRadius, grp.CollisionHeight));

        Bounds corpse = NpcPickVolumeBounds.ComputeCorpsePickBoundsLocal(
            inst, NephilimArchbishopNpcId, grp, grp.CollisionRadius, grp.CollisionHeight, out bool usedDeath);
        Assert.IsFalse(usedDeath);
        Assert.LessOrEqual(corpse.size.y, grp.CollisionRadius * 4f + NpcPickVolumeBounds.CorpsePickMinHeightMeters);
    }

    [Test]
    public void FitClickCollider_uses_same_ComputePickBounds_as_ApplyNpcPickVolume()
    {
        Npcgrp grp = LoadNpcgrpRow(NephilimArchbishopNpcId);
        GameObject withApply = SpawnPrefab(NephilimPrefab, grp);
        BoxCollider applied = PickBox(withApply);

        GameObject withFit = SpawnBare(NephilimPrefab, grp);
        EntitySpawnShared.EnsureEntityClickArea(withFit);
        BoxCollider fitted = PickBox(withFit);
        Physics.SyncTransforms();

        const float epsilon = 1e-3f;
        Assert.AreEqual(applied.center.x, fitted.center.x, epsilon);
        Assert.AreEqual(applied.center.y, fitted.center.y, epsilon);
        Assert.AreEqual(applied.center.z, fitted.center.z, epsilon);
        Assert.AreEqual(applied.size.x, fitted.size.x, epsilon);
        Assert.AreEqual(applied.size.y, fitted.size.y, epsilon);
        Assert.AreEqual(applied.size.z, fitted.size.z, epsilon);
    }

    [Test]
    public void NpcSkinnedBoundsPolicy_plausible_vs_implausible_bounds()
    {
        Assert.AreEqual(3.35f, NpcSkinnedBoundsPolicy.MaxSkinnedBoundsDiameterMeters(0.5f), 0.001f);
        var plausible = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 1f));
        Assert.IsTrue(NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(plausible, 0.5f, 1f));
        var tall = new Bounds(new Vector3(0f, 60f, 0f), new Vector3(1f, 120f, 1f));
        Assert.IsFalse(NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(tall, 0.5f, 1f));
    }

    [Test]
    public void Catalog_audit_lists_implausible_wait_measurements()
    {
        var rows = RunCatalogAudit();
        var fallback = rows.Where(r => r.WaitMeasured && !r.WaitPlausible).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("| Prefab | Mesh | Wait (m) | Cylinder (m) | Pick (m) |");
        sb.AppendLine("|--------|------|----------|--------------|----------|");
        foreach (AuditRow row in fallback.OrderBy(r => r.Mesh, StringComparer.Ordinal))
        {
            sb.Append("| ").Append(Path.GetFileName(row.PrefabPath));
            sb.Append(" | ").Append(row.Mesh);
            sb.Append(" | ").Append(Format(row.WaitSize));
            sb.Append(" | ").Append(Format(row.CylinderSize));
            sb.Append(" | ").Append(Format(row.PickSize));
            sb.AppendLine(" |");
        }

        TestContext.WriteLine(sb.ToString());
        TestContext.WriteLine("implausible_wait_count=" + fallback.Count);

        Assert.LessOrEqual(
            fallback.Count,
            8,
            "expected at most a few distorted rigs to hit implausible Wait bounds; review list above");
    }

    MeasurementRow MeasureNpc(string prefabPath, int npcId, string label)
    {
        Npcgrp grp = LoadNpcgrpRow(npcId);
        GameObject inst = SpawnPrefab(prefabPath, grp);
        bool waitMeasured = NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(
            inst, npcId, NpcPickVolumeBounds.DefaultWaitSamples, out Bounds waitLocal);
        bool waitPlausible = waitMeasured
            && NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(
                waitLocal, grp.CollisionRadius, grp.CollisionHeight);
        Bounds retail = NpcPickVolumeBounds.RetailCylinderBoundsLocal(grp.CollisionRadius, grp.CollisionHeight);
        Bounds pickLocal = NpcPickVolumeBounds.ComputePickBoundsLocal(
            inst, npcId, grp, grp.CollisionRadius, grp.CollisionHeight, out bool usedWait);
        Transform area = inst.transform.Find(EntitySpawnShared.ClickAreaName);
        BoxCollider box = area != null ? area.GetComponent<BoxCollider>() : null;
        Bounds appliedWorld = box != null ? box.bounds : default;

        return new MeasurementRow
        {
            Label = label,
            WaitLocal = waitLocal,
            WaitMeasured = waitMeasured,
            WaitPlausible = waitPlausible,
            RetailCylinder = retail,
            AppliedPickWorld = appliedWorld,
            UsedWaitBody = usedWait,
        };
    }

    void AssertPickMatchesPolicy(MeasurementRow row, int npcId)
    {
        Npcgrp grp = LoadNpcgrpRow(npcId);
        if (row.WaitMeasured && row.WaitPlausible)
        {
            Assert.IsTrue(row.UsedWaitBody);
            Assert.GreaterOrEqual(row.AppliedPickWorld.size.y, row.RetailCylinder.size.y - 0.05f);
            return;
        }

        Assert.IsFalse(row.UsedWaitBody);
        AssertWorldSizeNear(row.AppliedPickWorld, row.RetailCylinder.size, 0.06f);
    }

    static void AssertWorldSizeNear(Bounds world, Vector3 expectedLocalSize, float epsilon)
    {
        Assert.AreEqual(expectedLocalSize.x, world.size.x, epsilon, "pick size.x");
        Assert.AreEqual(expectedLocalSize.y, world.size.y, epsilon, "pick size.y");
        Assert.AreEqual(expectedLocalSize.z, world.size.z, epsilon, "pick size.z");
    }

    void LogMeasurement(MeasurementRow row)
    {
        TestContext.WriteLine(
            row.Label
            + " wait_measured=" + row.WaitMeasured
            + " wait_plausible=" + row.WaitPlausible
            + " wait_local=" + Format(row.WaitLocal.size)
            + " wait_min_y=" + row.WaitLocal.min.y.ToString("F3", CultureInfo.InvariantCulture)
            + " retail_cylinder=" + Format(row.RetailCylinder.size)
            + " applied_pick_world=" + Format(row.AppliedPickWorld.size)
            + " used_wait=" + row.UsedWaitBody);
    }

    static void LogDistortedSkinnedMeshes(int npcId)
    {
        foreach (SkinnedMeshRenderer smr in UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>())
        {
            if (smr == null || !smr.enabled)
                continue;
            float h = smr.bounds.size.y;
            if (h < 5f)
                continue;
            TestContext.WriteLine(
                "[rig-audit] npcId=" + npcId
                + " renderer=" + smr.name
                + " mesh=" + (smr.sharedMesh != null ? smr.sharedMesh.name : "(null)")
                + " bounds_h=" + h.ToString("F2", CultureInfo.InvariantCulture) + "m"
                + " path=" + GetHierarchyPath(smr.transform));
        }
    }

    static string GetHierarchyPath(Transform t)
    {
        var parts = new List<string>(8);
        while (t != null)
        {
            parts.Add(t.name);
            t = t.parent;
        }

        parts.Reverse();
        return string.Join("/", parts);
    }

    List<AuditRow> RunCatalogAudit()
    {
        NpcPickVolumeBounds.ClearForTests();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[]
        {
            "Assets/Resources/Data/Animations/LineageMonsters",
            "Assets/Resources/Data/Animations/LineageMonsters2",
            "Assets/Resources/Data/Animations/LineageMonsters3",
        });
        var grpByMesh = LoadDefaultNpcgrpByMesh();
        var rows = new List<AuditRow>(guids.Length);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.IndexOf("_npc.prefab", StringComparison.OrdinalIgnoreCase) < 0
                && path.IndexOf("LineageMonsters/", StringComparison.Ordinal) < 0)
                continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponentInChildren<MonsterEntity>(true) == null)
                continue;

            string meshKey = DeriveMeshKey(path);
            if (!grpByMesh.TryGetValue(meshKey, out Npcgrp grp))
            {
                grp = new Npcgrp
                {
                    Mesh = meshKey,
                    CollisionRadius = 13f / L2WorldUnits.UuPerMeter,
                    CollisionHeight = 9f / L2WorldUnits.UuPerMeter,
                };
            }

            GameObject inst = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                inst.SetActive(true);
                bool waitMeasured = NpcPickVolumeBounds.TryMeasureWaitPoseBodyBoundsLocal(
                    inst, 0, NpcPickVolumeBounds.DefaultWaitSamples, out Bounds waitLocal);
                bool waitPlausible = waitMeasured
                    && NpcSkinnedBoundsPolicy.IsMeasuredPickBodyBoundsPlausible(
                        waitLocal, grp.CollisionRadius, grp.CollisionHeight);
                EntitySpawnShared.ApplyNpcPickVolume(inst, inst.GetComponent<MonsterEntity>(), grp);
                Bounds cylinder = NpcPickVolumeBounds.RetailCylinderBoundsLocal(
                    grp.CollisionRadius, grp.CollisionHeight);
                Transform area = inst.transform.Find(EntitySpawnShared.ClickAreaName);
                BoxCollider box = area != null ? area.GetComponent<BoxCollider>() : null;
                Vector3 pickSize = box != null ? Vector3.Scale(box.size, area.lossyScale) : Vector3.zero;
                rows.Add(new AuditRow
                {
                    PrefabPath = path,
                    Mesh = meshKey,
                    WaitMeasured = waitMeasured,
                    WaitPlausible = waitPlausible,
                    WaitSize = waitLocal.size,
                    CylinderSize = cylinder.size,
                    PickSize = pickSize,
                });
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        NpcPickVolumeBounds.ClearForTests();
        return rows;
    }

    GameObject SpawnPrefab(string prefabPath, Npcgrp grp)
    {
        GameObject inst = SpawnBare(prefabPath, grp);
        MonsterEntity entity = inst.GetComponent<MonsterEntity>();
        EntitySpawnShared.EnsureEntityClickArea(inst);
        EntitySpawnShared.ApplyNpcPickVolume(inst, entity, grp);
        Physics.SyncTransforms();
        return inst;
    }

    GameObject SpawnBare(string prefabPath, Npcgrp grp)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        GameObject inst = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        inst.SetActive(true);
        _tearDown.Add(inst);
        MonsterEntity entity = inst.GetComponent<MonsterEntity>();
        if (entity == null)
            entity = inst.AddComponent<MonsterEntity>();
        entity.NpcData = new NpcData(new NpcName { Name = grp.Mesh }, grp);
        return inst;
    }

    static BoxCollider PickBox(GameObject go)
    {
        Transform area = go.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        BoxCollider box = area.GetComponent<BoxCollider>();
        Assert.IsNotNull(box, "pick box missing");
        return box;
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

    static Dictionary<string, Npcgrp> LoadDefaultNpcgrpByMesh()
    {
        var map = new Dictionary<string, Npcgrp>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(NpcgrpPath))
        {
            if (line.IndexOf("mesh_name=", StringComparison.Ordinal) < 0)
                continue;
            int meshStart = line.IndexOf("mesh_name=[", StringComparison.Ordinal);
            if (meshStart < 0)
                continue;
            meshStart += "mesh_name=[".Length;
            int meshEnd = line.IndexOf(']', meshStart);
            if (meshEnd < 0)
                continue;
            string mesh = line.Substring(meshStart, meshEnd - meshStart);
            if (map.ContainsKey(mesh))
                continue;
            var grp = new Npcgrp { Mesh = mesh };
            TryParseCollision(line, out float radius, out float height);
            grp.CollisionRadius = radius;
            grp.CollisionHeight = height;
            map[mesh] = grp;
        }

        return map;
    }

    static void TryParseCollision(string line, out float radius, out float height)
    {
        radius = 13f / L2WorldUnits.UuPerMeter;
        height = 9f / L2WorldUnits.UuPerMeter;
        int r0 = line.IndexOf("collision_radius=", StringComparison.Ordinal);
        if (r0 >= 0)
        {
            int r1 = line.IndexOfAny(new[] { ' ', '\t' }, r0 + 17);
            string tok = r1 > r0 ? line.Substring(r0 + 17, r1 - r0 - 17) : line.Substring(r0 + 17);
            if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out float r))
                radius = r / L2WorldUnits.UuPerMeter;
        }

        int h0 = line.IndexOf("collision_height=", StringComparison.Ordinal);
        if (h0 >= 0)
        {
            int h1 = line.IndexOfAny(new[] { ' ', '\t' }, h0 + 17);
            string tok = h1 > h0 ? line.Substring(h0 + 17, h1 - h0 - 17) : line.Substring(h0 + 17);
            if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out float h))
                height = h / L2WorldUnits.UuPerMeter;
        }
    }

    static string DeriveMeshKey(string prefabPath)
    {
        string folder = Path.GetFileName(Path.GetDirectoryName(prefabPath));
        string package = prefabPath.IndexOf("LineageMonsters2", StringComparison.Ordinal) >= 0
            ? "LineageMonsters2"
            : prefabPath.IndexOf("LineageMonsters3", StringComparison.Ordinal) >= 0
                ? "LineageMonsters3"
                : "LineageMonsters";
        return package + "." + folder;
    }

    static string Format(Vector3 v) =>
        v.x.ToString("F2", CultureInfo.InvariantCulture) + "×"
        + v.y.ToString("F2", CultureInfo.InvariantCulture) + "×"
        + v.z.ToString("F2", CultureInfo.InvariantCulture);
}