using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3541: Dion NW city wall (<c>Dion_SV_S.DS_Wall_obj</c>) must bind all three retail material slots
/// on every baked <c>StaticMeshes.prefab</c> actor. A single-slot bake hides gate/inwall submeshes.
/// </summary>
public sealed class Issue3541Dion20_22CityWallMaterialSlotsEditModeTests
{
    const string PrefabPath = "Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab";
    const string MeshRef = "Dion_SV_S.DS_Wall_obj";
    const string FbxPath = "Assets/Resources/Data/StaticMeshes/Dion_SV_S/DS_Wall_obj.fbx";

    static readonly string[] ExpectedUeSlots =
    {
        "dion_sv_t.di_gatewall1",
        "dion_sv_t.di_s_inwall",
        "dion_sv_t.di_s_wall09",
    };

    static readonly HashSet<string> NwRegressionActors = new HashSet<string>
    {
        "StaticMeshActor1640",
        "StaticMeshActor1647",
        "StaticMeshActor1650",
        "StaticMeshActor1655",
        "StaticMeshActor1658",
    };

    [Test]
    public void AssignMissingSlots_on_DS_Wall_obj_fbx_fills_renderer_slot_count_to_submeshes()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        Assert.IsNotNull(fbx);
        GameObject instance = Object.Instantiate(fbx);
        try
        {
            MeshFilter mf = instance.GetComponentInChildren<MeshFilter>();
            MeshRenderer mr = instance.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mr);
            int subMeshCount = mf.sharedMesh.subMeshCount;
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(instance, FbxPath, MeshRef);
            Material[] mats = mr.sharedMaterials;
            Assert.AreEqual(subMeshCount, mats.Length);
            for (int i = 0; i < ExpectedUeSlots.Length && i < mats.Length; i++)
            {
                Assert.IsNotNull(mats[i], "slot " + i + " must bind committed material for " + ExpectedUeSlots[i]);
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Dion_20_22_DS_Wall_obj_fbx_has_three_retail_submeshes()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        Assert.IsNotNull(fbx, FbxPath);
        Mesh mesh = fbx.GetComponentInChildren<MeshFilter>().sharedMesh;
        Assert.IsNotNull(mesh);
        Assert.AreEqual(3, mesh.subMeshCount, "DS_Wall_obj retail props Materials[3]");
    }

    [Test]
    public void Dion_20_22_DS_Wall_obj_baked_actors_carry_three_committed_material_slots()
    {
        Assert.IsTrue(File.Exists(PrefabPath), "missing " + PrefabPath);
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(root);

        int wallActors = 0;
        var failures = new List<string>();
        foreach (Transform child in root.transform)
        {
            string meshRef = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
            if (meshRef != MeshRef)
                continue;
            wallActors++;
            MeshFilter mf = child.GetComponent<MeshFilter>();
            MeshRenderer mr = child.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mf, child.name + " missing MeshFilter");
            Assert.IsNotNull(mr, child.name + " missing MeshRenderer");
            Mesh mesh = mf.sharedMesh;
            Material[] mats = mr.sharedMaterials;
            if (mesh == null || mats == null || mesh.subMeshCount != mats.Length)
            {
                failures.Add(child.name + ": subMeshCount=" + (mesh != null ? mesh.subMeshCount : 0)
                    + " materialSlots=" + (mats != null ? mats.Length : 0));
                continue;
            }
            for (int i = 0; i < ExpectedUeSlots.Length; i++)
            {
                if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(
                        ExpectedUeSlots[i].Split('.')[0],
                        ExpectedUeSlots[i].Split('.')[1],
                        out string committedPath))
                {
                    failures.Add(child.name + ": missing committed mat row for " + ExpectedUeSlots[i]);
                    continue;
                }
                Material committed = AssetDatabase.LoadAssetAtPath<Material>(committedPath);
                if (mats[i] != committed)
                {
                    failures.Add(child.name + " slot " + i + " expected " + committedPath + " got "
                        + (mats[i] != null ? AssetDatabase.GetAssetPath(mats[i]) : "null"));
                }
            }
        }

        Assert.GreaterOrEqual(wallActors, 12, "expected DS_Wall_obj actors on Dion 20_22 tile");
        foreach (string actor in NwRegressionActors)
        {
            Transform t = root.transform.Find(actor);
            Assert.IsNotNull(t, "missing NW regression actor " + actor);
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }
}