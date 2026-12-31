using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3017 condition 5: catalog pick-volume growth vs retail cylinder for all monster NPC prefabs.</summary>
public sealed class NpcPickVolumeCatalogGrowth3017EditModeTests
{
    struct GrowthRow
    {
        public string PrefabPath;
        public string Mesh;
        public Vector3 CylinderSize;
        public Vector3 PickSize;
        public float VolumeGrowth;
    }

    [Test]
    public void Catalog_logs_largest_pick_volume_growth_vs_cylinder()
    {
        NpcPickVolumeBounds.ClearForTests();
        bool ignoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[]
        {
            "Assets/Resources/Data/Animations/LineageMonsters",
            "Assets/Resources/Data/Animations/LineageMonsters2",
            "Assets/Resources/Data/Animations/LineageMonsters3",
        });
        var rows = new List<GrowthRow>(guids.Length);
        var grpByMesh = LoadDefaultNpcgrpByMesh();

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
                    NpcId = 0,
                    Mesh = meshKey,
                    CollisionRadius = 13f / L2WorldUnits.UuPerMeter,
                    CollisionHeight = 9f / L2WorldUnits.UuPerMeter,
                    ClassName = "LineageMonster.unknown",
                };
            }

            GameObject inst = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                inst.SetActive(true);
                MonsterEntity entity = inst.GetComponentInChildren<MonsterEntity>(true);
                if (entity == null)
                    continue;
                EntitySpawnShared.EnsureEntityClickArea(inst);
                EntitySpawnShared.ApplyNpcPickVolume(inst, entity, grp);
                Bounds cylinder = NpcPickVolumeBounds.RetailCylinderBoundsLocal(grp.CollisionRadius, grp.CollisionHeight);
                Transform area = inst.transform.Find(EntitySpawnShared.ClickAreaName);
                BoxCollider box = area != null ? area.GetComponent<BoxCollider>() : null;
                if (box == null)
                    continue;
                Vector3 pickSize = Vector3.Scale(box.size, area.lossyScale);
                float cylVol = cylinder.size.x * cylinder.size.y * cylinder.size.z;
                float pickVol = pickSize.x * pickSize.y * pickSize.z;
                float growth = cylVol > 1e-6f ? pickVol / cylVol : 0f;
                rows.Add(new GrowthRow
                {
                    PrefabPath = path,
                    Mesh = meshKey,
                    CylinderSize = cylinder.size,
                    PickSize = pickSize,
                    VolumeGrowth = growth,
                });
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        List<GrowthRow> top = rows.OrderByDescending(r => r.VolumeGrowth).Take(25).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("| Prefab | Mesh | Cylinder (m) | Pick (m) | Volume growth |");
        sb.AppendLine("|--------|------|--------------|----------|---------------|");
        foreach (GrowthRow row in top)
        {
            sb.Append("| ").Append(Path.GetFileName(row.PrefabPath));
            sb.Append(" | ").Append(row.Mesh);
            sb.Append(" | ").Append(Format(row.CylinderSize));
            sb.Append(" | ").Append(Format(row.PickSize));
            sb.Append(" | ").Append(row.VolumeGrowth.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine(" |");
        }

        TestContext.WriteLine(sb.ToString());
        Assert.Greater(rows.Count, 50, "expected a substantial monster prefab catalog");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = ignoreLogs;
            NpcPickVolumeBounds.ClearForTests();
        }
    }

    static Dictionary<string, Npcgrp> LoadDefaultNpcgrpByMesh()
    {
        var map = new Dictionary<string, Npcgrp>(StringComparer.OrdinalIgnoreCase);
        string npcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";
        foreach (string line in File.ReadAllLines(npcgrpPath))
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