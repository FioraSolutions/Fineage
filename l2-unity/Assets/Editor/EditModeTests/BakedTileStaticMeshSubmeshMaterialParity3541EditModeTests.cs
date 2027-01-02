using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3541: every baked tile StaticMeshes actor must serialize one renderer material per Unity submesh.
/// </summary>
public sealed class BakedTileStaticMeshSubmeshMaterialParity3541EditModeTests
{
    const int MaxReportedFailures = 40;

    [Test]
    public void Shipped_tiles_StaticMeshes_prefab_material_slots_match_mesh_subMeshCount()
    {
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
                MeshFilter mf = child.GetComponent<MeshFilter>();
                MeshRenderer mr = child.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null)
                    continue;

                actorsChecked++;
                int subMeshCount = mf.sharedMesh.subMeshCount;
                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length != subMeshCount)
                {
                    failures.Add(tile + "/" + child.name + " (" + L2StaticMeshActorRef.GetMeshRef(child.gameObject)
                        + "): subMeshCount=" + subMeshCount + " materialSlots="
                        + (mats != null ? mats.Length : 0));
                }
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
}