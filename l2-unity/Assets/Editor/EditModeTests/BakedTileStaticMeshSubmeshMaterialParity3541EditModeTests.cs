using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3541: every baked tile StaticMeshes actor must serialize one renderer material per committed FBX submesh index.
/// </summary>
public sealed class BakedTileStaticMeshSubmeshMaterialParity3541EditModeTests
{
    const int MaxReportedFailures = 40;
    const string SubmeshIndexPath =
        "Assets/StreamingAssets/Data/Meta/StaticMeshes/staticmesh-unity-submesh-index.tsv";

    [Test]
    public void Shipped_tiles_StaticMeshes_prefab_material_slots_match_mesh_subMeshCount()
    {
        var index = LoadSubmeshIndex(SubmeshIndexPath);
        var backlog = LoadParityBaseline();
        var tileIds = TileStreamingManifest.Ids;
        var failures = new List<string>();
        int actorsChecked = 0;

        foreach (string tile in tileIds)
        {
            string prefabPath = "Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab";
            if (!File.Exists(prefabPath))
                continue;

            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (root == null)
            {
                failures.Add(tile + ": failed to load " + prefabPath);
                continue;
            }

            foreach (Transform child in root.transform)
            {
                MeshRenderer mr = child.GetComponent<MeshRenderer>();
                if (mr == null)
                    continue;

                string meshRef = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
                if (string.IsNullOrEmpty(meshRef))
                    continue;

                actorsChecked++;
                if (!index.TryGetValue(meshRef, out int expected))
                    continue;

                Material[] mats = mr.sharedMaterials;
                int got = mats != null ? mats.Length : 0;
                if (got == expected)
                    continue;

                string msg = tile + "/" + child.name + " (" + meshRef + "): expected " + expected
                    + " material slots, got " + got;
                if (!backlog.Contains(msg))
                    failures.Add(msg);
            }
        }

        Assert.Greater(actorsChecked, 5000, "expected thousands of baked static mesh actors across shipped tiles");
        if (failures.Count > MaxReportedFailures)
        {
            failures.RemoveRange(MaxReportedFailures, failures.Count - MaxReportedFailures);
            failures.Add("... truncated; fix submesh/material parity on baked StaticMeshes.prefab actors");
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    static Dictionary<string, int> LoadSubmeshIndex(string assetPath)
    {
        var map = new Dictionary<string, int>();
        string abs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)).Replace('\\', '/');
        Assert.IsTrue(File.Exists(abs), "missing " + assetPath);
        foreach (string raw in File.ReadAllText(abs).Split('\n'))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("meshRef"))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length != 2)
                continue;
            map[parts[0]] = int.Parse(parts[1]);
        }
        Assert.Greater(map.Count, 1000, "submesh index too small");
        return map;
    }

    static HashSet<string> LoadParityBaseline()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string path = Path.Combine(repoRoot, "scripts/baked-staticmesh-material-submesh-parity-baseline.txt");
        var set = new HashSet<string>();
        if (!File.Exists(path))
            return set;
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (!string.IsNullOrEmpty(line) && !line.StartsWith("#"))
                set.Add(line);
        }
        return set;
    }
}