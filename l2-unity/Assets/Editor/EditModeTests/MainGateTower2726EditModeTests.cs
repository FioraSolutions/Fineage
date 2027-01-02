using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2726 Dion/Gludio castle: <c>castle_kent_s.Main_Gate_Tower</c> must ship all UE2 material-slot geometry,
/// including <c>GL_CA_in_wall</c> under the front bridge (StaticMeshActor1208 on tile 20_22).
/// </summary>
public sealed class MainGateTower2726EditModeTests
{
    const string MeshRef = "castle_kent_s.Main_Gate_Tower";
    const string PackageFolder = "Castle_Kent_s";
    const string MeshName = "Main_Gate_Tower";
    const string InWallMatName = "GL_CA_in_wall";
    const int InWallSlotIndex = 17;
    const int ExpectedInWallTriCount = 34;

    static Mesh LoadCommittedFbxMesh()
    {
        string fbxPath = L2Ue2StaticMeshFbxSlotGeometry.ResourcesStaticMeshFbxPath(PackageFolder, MeshName);
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        Assert.IsNotNull(assets, "missing FBX at " + fbxPath);
        Mesh mesh = null;
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Mesh m && m.vertexCount > 0)
            {
                mesh = m;
                break;
            }
        }
        Assert.IsNotNull(mesh, "no mesh in " + fbxPath);
        return mesh;
    }

    [Test]
    public void Main_Gate_Tower_fbx_matches_ue2_collision_slots_and_in_wall_geometry()
    {
        Assert.IsTrue(
            L2Ue2StaticMeshCollisionIndex.Default.TryGet(MeshRef, out var entry),
            "collision index missing " + MeshRef);

        Mesh mesh = LoadCommittedFbxMesh();
        L2Ue2StaticMeshFbxSlotGeometry.RequireNonEmptySlotsOrThrow(mesh, entry, MeshRef);

        Assert.AreEqual(InWallMatName, entry.Slots[InWallSlotIndex].MaterialName);
        int inWallTris = mesh.GetTriangles(InWallSlotIndex).Length / 3;
        Assert.AreEqual(
            ExpectedInWallTriCount,
            inWallTris,
            "GL_CA_in_wall triangle count must match shared castle_kent kit panel");
    }

    [Test]
    public void Dion_20_22_StaticMeshActor1208_renderer_has_25_slots_with_in_wall_at_17()
    {
        const string prefabPath = "Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab);

        Transform gate = null;
        foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (!string.Equals(t.name, "StaticMeshActor1208", StringComparison.Ordinal))
                continue;
            var collision = t.GetComponent<L2InterludeStaticMeshActorCollision>();
            Assert.IsNotNull(collision);
            Assert.AreEqual("Castle_Kent_s.Main_Gate_Tower", collision.meshRef);
            gate = t;
            break;
        }
        Assert.IsNotNull(gate, "StaticMeshActor1208 not found on 20_22");

        var mf = gate.GetComponent<MeshFilter>();
        var mr = gate.GetComponent<MeshRenderer>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mr);
        Assert.AreEqual(25, mf.sharedMesh.subMeshCount);
        Material[] mats = mr.sharedMaterials;
        Assert.AreEqual(25, mats.Length);
        Assert.IsNotNull(mats[InWallSlotIndex], "slot 17 material missing");
        Assert.IsTrue(
            mats[InWallSlotIndex].name.IndexOf(InWallMatName, StringComparison.OrdinalIgnoreCase) >= 0,
            "slot 17 expected " + InWallMatName + " got " + mats[InWallSlotIndex].name);

        Vector3 expected = new Vector3(2987.962f, -44.723812f, 424.97107f);
        Assert.Less(Vector3.Distance(gate.localPosition, expected), 0.15f);
    }
}