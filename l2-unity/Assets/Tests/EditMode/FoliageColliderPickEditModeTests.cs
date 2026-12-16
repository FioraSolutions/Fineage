using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2309: zero-extent click/move rays must pass through tree crown (AlphaTest foliage)
/// and hit walkable geometry behind; trunk submeshes still block (UE2 StaticMeshActor defaults:
/// bBlockZeroExtentTraces on Actor.uc, solid shell on mesh — see L2StaticMeshColliderBake).
/// </summary>
public sealed class FoliageColliderPickEditModeTests
{
    const string BarkMaterialPath =
        "Assets/Resources/Data/Textures/oren_tree_t/Materials/Oren_Darkelf_bark006.mat";
    const string LeafMaterialPath =
        "Assets/Resources/Data/StaticMeshes/Oren_tree_S/Materials/Oren_Darkelf_Leaf004_1.mat";
    const string DarkElfTilePrefabPath = "Assets/Resources/Data/Maps/20_18/StaticMeshes.prefab";
    const string DarkElfTreeMeshName = "Oren_tree_S.DarkElf.Oren_Darkelf_tree11";

    readonly List<Object> _cleanup = new List<Object>();
    GameObject _root;

    [TearDown]
    public void TearDown()
    {
        if (_root != null)
            Object.DestroyImmediate(_root);
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    [Test]
    public void Baked_dark_elf_tree_prefab_collider_is_not_the_full_render_mesh()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(DarkElfTilePrefabPath);
        Assert.IsNotNull(prefabRoot, DarkElfTilePrefabPath);
        var filters = prefabRoot.GetComponentsInChildren<MeshFilter>(true);
        bool found = false;
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null
                || L2StaticMeshActorRef.GetMeshRef(mf.gameObject) != DarkElfTreeMeshName)
                continue;
            var mc = mf.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc, mf.gameObject.name + " missing MeshCollider");
            Assert.IsNotNull(mc.sharedMesh, mf.gameObject.name + " MeshCollider mesh");
            Assert.AreNotSame(
                mf.sharedMesh,
                mc.sharedMesh,
                "tree crown foliage must be stripped from the physics mesh in the one collider bake path");
            found = true;
            break;
        }
        Assert.IsTrue(found, "no " + DarkElfTreeMeshName + " in " + DarkElfTilePrefabPath);
    }

    [Test]
    public void Zero_extent_ray_through_crown_hits_ground_trunk_ray_is_blocked()
    {
        Material bark = AssetDatabase.LoadAssetAtPath<Material>(BarkMaterialPath);
        Material leaf = AssetDatabase.LoadAssetAtPath<Material>(LeafMaterialPath);
        Assert.IsNotNull(bark, BarkMaterialPath);
        Assert.IsNotNull(leaf, LeafMaterialPath);
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(leaf));
        Assert.IsTrue(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(bark));

        Mesh renderMesh = BuildDarkElfTreeStandInMesh();
        _cleanup.Add(renderMesh);

        Mesh colliderMesh = L2StaticMeshColliderBake.ResolveColliderMesh(
            renderMesh, new[] { bark, leaf }, "FoliageColliderPickEditModeTests.tree");
        Assert.IsNotNull(colliderMesh);
        Assert.AreNotSame(renderMesh, colliderMesh);

        int groundLayer = LayerMask.NameToLayer("Default");
        int staticMeshLayer = LayerMask.NameToLayer("StaticMesh");
        Assert.GreaterOrEqual(groundLayer, 0);
        Assert.GreaterOrEqual(staticMeshLayer, 0);

        _root = new GameObject("foliage_pick_test_root");
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "ground";
        ground.transform.SetParent(_root.transform, false);
        ground.transform.localScale = new Vector3(40f, 0.5f, 40f);
        ground.transform.localPosition = new Vector3(0f, -0.25f, 0f);
        ground.layer = groundLayer;

        var treeGo = new GameObject("tree");
        treeGo.transform.SetParent(_root.transform, false);
        treeGo.transform.localPosition = Vector3.zero;
        treeGo.layer = staticMeshLayer;
        var mf = treeGo.AddComponent<MeshFilter>();
        mf.sharedMesh = renderMesh;
        var mr = treeGo.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { bark, leaf };
        var mc = treeGo.AddComponent<MeshCollider>();
        mc.sharedMesh = colliderMesh;

        Physics.SyncTransforms();

        Vector3 crownProbe = new Vector3(0f, 4.5f, 0f);
        Ray crownRay = new Ray(crownProbe + Vector3.up * 5f, Vector3.down);
        LayerMask moveMask = ~LayerMask.GetMask("EntityClick");
        Assert.IsTrue(
            Physics.Raycast(crownRay, out RaycastHit crownHit, 50f, moveMask),
            "expected a hit through foliage to walkable geometry");
        Assert.AreSame(ground.GetComponent<Collider>(), crownHit.collider, "crown ray must reach the ground, not foliage");

        Vector3 trunkProbe = new Vector3(0f, 1.2f, 0f);
        Ray trunkRay = new Ray(trunkProbe + Vector3.forward * 8f, Vector3.back);
        Assert.IsTrue(
            Physics.Raycast(trunkRay, out RaycastHit trunkHit, 50f, moveMask),
            "expected trunk shell to block the ray");
        Assert.AreSame(mc, trunkHit.collider, "trunk ray must hit solid bark collider");
    }

    static Mesh BuildDarkElfTreeStandInMesh()
    {
        // Submesh 0: narrow trunk column. Submesh 1: wide crown sheet above trunk.
        Vector3[] verts =
        {
            new Vector3(-0.35f, 0f, -0.35f),
            new Vector3(0.35f, 0f, -0.35f),
            new Vector3(0.35f, 3f, -0.35f),
            new Vector3(-0.35f, 3f, -0.35f),
            new Vector3(-0.35f, 0f, 0.35f),
            new Vector3(0.35f, 0f, 0.35f),
            new Vector3(0.35f, 3f, 0.35f),
            new Vector3(-0.35f, 3f, 0.35f),
            new Vector3(-3f, 3.2f, -3f),
            new Vector3(3f, 3.2f, -3f),
            new Vector3(3f, 6f, -3f),
            new Vector3(-3f, 6f, -3f),
        };
        int[] trunk =
        {
            0, 1, 2, 0, 2, 3,
            5, 4, 7, 5, 7, 6,
            0, 4, 5, 0, 5, 1,
            1, 5, 6, 1, 6, 2,
            2, 6, 7, 2, 7, 3,
            3, 7, 4, 3, 4, 0,
        };
        int[] crown =
        {
            8, 9, 10, 8, 10, 11,
        };
        var mesh = new Mesh { name = "DarkElfTreeStandIn" };
        mesh.vertices = verts;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(trunk, 0);
        mesh.SetTriangles(crown, 1);
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }
}