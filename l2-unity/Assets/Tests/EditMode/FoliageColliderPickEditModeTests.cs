using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2309 red-proof / fix gate: uses only committed <c>StaticMeshes.prefab</c> geometry and
/// <see cref="MeshCollider"/> shells (present on <c>origin/dev</c>). On dev the collider mesh equals
/// the render mesh, so a vertical ray through the leaf submesh hits the tree before the ground.
/// After solid-subset collider bake, the same ray reaches walkable geometry; a horizontal ray through
/// the bark submesh still hits the trunk collider.
/// </summary>
public sealed class FoliageColliderPickEditModeTests
{
    const string MapsRoot = "Assets/Resources/Data/Maps";
    const string DarkElfTilePrefabPath = MapsRoot + "/20_18/StaticMeshes.prefab";
    const string DarkElfTreeMeshName = "Oren_tree_S.DarkElf.Oren_Darkelf_tree11";

    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();
    GameObject _root;

    [TearDown]
    public void TearDown()
    {
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    [Test]
    public void Foliage_only_mesh_does_not_block_vertical_pick_ray()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(DarkElfTilePrefabPath);
        Assert.IsNotNull(prefabRoot, DarkElfTilePrefabPath);
        Assert.IsTrue(
            TryPickBakedTreeActor(prefabRoot.transform, DarkElfTreeMeshName, out Transform treeInPrefab),
            "no " + DarkElfTreeMeshName + " in " + DarkElfTilePrefabPath);

        MeshFilter srcMf = treeInPrefab.GetComponent<MeshFilter>();
        MeshRenderer srcMr = treeInPrefab.GetComponent<MeshRenderer>();
        Assert.IsNotNull(srcMf);
        Assert.IsNotNull(srcMr);

        int leafSubmesh = FindSubmeshIndexByMaterialToken(srcMr.sharedMaterials, "Leaf");
        Assert.GreaterOrEqual(leafSubmesh, 0);

        var foliageGo = new GameObject("foliage_only_shell");
        _cleanup.Add(foliageGo);
        var mf = foliageGo.AddComponent<MeshFilter>();
        var mr = foliageGo.AddComponent<MeshRenderer>();
        mf.sharedMesh = srcMf.sharedMesh;
        Material leafMat = srcMr.sharedMaterials[leafSubmesh];
        Assert.IsNotNull(leafMat);
        var mats = new Material[srcMf.sharedMesh.subMeshCount];
        for (int i = 0; i < mats.Length; i++)
            mats[i] = i == leafSubmesh ? leafMat : leafMat;
        mr.sharedMaterials = mats;

        var noColSlots = new L2Ue2StaticMeshCollisionSlot[srcMf.sharedMesh.subMeshCount];
        for (int i = 0; i < noColSlots.Length; i++)
            noColSlots[i] = new L2Ue2StaticMeshCollisionSlot(leafMat.name, false);
        var noColEntry = new L2Ue2StaticMeshCollisionEntry(
            DarkElfTreeMeshName, "Oren_tree_S", "Oren_Darkelf_tree11", false, false, false, noColSlots);
        L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult bake =
            L2StaticMeshColliderBake.ResolveColliderMesh(mf.sharedMesh, mr.sharedMaterials, DarkElfTreeMeshName, noColEntry);
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.NoCollider, bake.Kind);
        Assert.AreEqual(L2StaticMeshColliderBake.DefaultLayerName, bake.LayerName);
        Assert.IsNull(foliageGo.GetComponent<MeshCollider>());

        _root = new GameObject("foliage_only_ray_root");
        foliageGo.transform.SetParent(_root.transform, false);
        foliageGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        int groundLayer = LayerMask.NameToLayer("Default");
        Assert.GreaterOrEqual(groundLayer, 0);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.SetParent(_root.transform, false);
        ground.transform.localScale = new Vector3(40f, 0.5f, 40f);
        ground.transform.position = new Vector3(0f, -2f, 0f);
        ground.layer = groundLayer;
        Collider groundCol = ground.GetComponent<Collider>();
        Physics.SyncTransforms();

        Bounds leafLocal = ComputeSubmeshBounds(mf.sharedMesh, leafSubmesh);
        Vector3 crownLocal = new Vector3(
            leafLocal.center.x,
            leafLocal.max.y - 0.05f * leafLocal.size.y,
            leafLocal.center.z);
        Vector3 crownWorld = foliageGo.transform.TransformPoint(crownLocal);
        Ray crownRay = new Ray(crownWorld + Vector3.up * 12f, Vector3.down);
        LayerMask moveMask = ~LayerMask.GetMask("EntityClick");
        Assert.IsTrue(Physics.Raycast(crownRay, out RaycastHit hit, 30f, moveMask),
            "ray through foliage-only shell must reach walkable geometry");
        Assert.AreSame(groundCol, hit.collider);
    }

    [Test]
    public void Zero_extent_ray_through_crown_hits_ground_trunk_ray_is_blocked()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(DarkElfTilePrefabPath);
        Assert.IsNotNull(prefabRoot, DarkElfTilePrefabPath);
        Assert.IsTrue(
            TryPickBakedTreeActor(prefabRoot.transform, DarkElfTreeMeshName, out Transform treeInPrefab),
            "no " + DarkElfTreeMeshName + " with MeshCollider in " + DarkElfTilePrefabPath);

        var tree = UnityEngine.Object.Instantiate(treeInPrefab.gameObject);
        _cleanup.Add(tree);
        tree.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        MeshFilter mf = tree.GetComponent<MeshFilter>();
        MeshRenderer mr = tree.GetComponent<MeshRenderer>();
        MeshCollider treeMc = tree.GetComponent<MeshCollider>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mr);
        Assert.IsNotNull(treeMc);
        Assert.IsNotNull(mf.sharedMesh);
        Assert.IsNotNull(treeMc.sharedMesh);
        Assert.IsTrue(treeMc.enabled);

        int leafSubmesh = FindSubmeshIndexByMaterialToken(mr.sharedMaterials, "Leaf");
        int barkSubmesh = FindSubmeshIndexByMaterialToken(mr.sharedMaterials, "bark");
        Assert.GreaterOrEqual(leafSubmesh, 0, "tree has no leaf (AlphaTest) material slot");
        Assert.GreaterOrEqual(barkSubmesh, 0, "tree has no bark material slot");

        Bounds leafLocal = ComputeSubmeshBounds(mf.sharedMesh, leafSubmesh);
        Bounds barkLocal = ComputeSubmeshBounds(mf.sharedMesh, barkSubmesh);
        Assert.Greater(leafLocal.size.y, 0.01f, "leaf submesh bounds empty");
        Assert.Greater(barkLocal.size.magnitude, 0.01f, "bark submesh bounds empty");

        int groundLayer = LayerMask.NameToLayer("Default");
        Assert.GreaterOrEqual(groundLayer, 0);

        _root = new GameObject("foliage_pick_test_root");
        Bounds treeWorld = TransformBounds(tree.transform, mf.sharedMesh.bounds);
        float groundY = treeWorld.min.y - 1f;
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "ground";
        ground.transform.SetParent(_root.transform, false);
        ground.transform.localScale = new Vector3(80f, 0.5f, 80f);
        ground.transform.position = new Vector3(treeWorld.center.x, groundY - 0.25f, treeWorld.center.z);
        ground.layer = groundLayer;
        Collider groundCol = ground.GetComponent<Collider>();

        tree.transform.SetParent(_root.transform, true);
        Physics.SyncTransforms();

        // Crown: near top-center of leaf submesh AABB (see FoliageColliderPickEditModeTests.cs ~91–96).
        Vector3 crownLocal = new Vector3(
            leafLocal.center.x,
            leafLocal.max.y - 0.05f * leafLocal.size.y,
            leafLocal.center.z);
        Vector3 crownWorld = tree.transform.TransformPoint(crownLocal);
        float crownRayStart = crownWorld.y + Mathf.Max(8f, leafLocal.extents.y * 2f);
        Ray crownRay = new Ray(new Vector3(crownWorld.x, crownRayStart, crownWorld.z), Vector3.down);

        // Trunk: through bark submesh center from +Z (horizontal zero-extent pick).
        Vector3 barkWorldCenter = tree.transform.TransformPoint(barkLocal.center);
        Vector3 trunkRayOrigin = barkWorldCenter + tree.transform.forward * (barkLocal.extents.z + 4f);
        Ray trunkRay = new Ray(trunkRayOrigin, -tree.transform.forward);

        LayerMask moveMask = ~LayerMask.GetMask("EntityClick");
        Assert.IsTrue(Physics.Raycast(crownRay, out RaycastHit crownHit, crownRayStart - groundY + 20f, moveMask),
            "expected a hit through foliage to walkable geometry");
        Assert.AreSame(groundCol, crownHit.collider,
            "crown ray must reach the ground, not tree MeshCollider (dev uses full render mesh on collider)");

        Assert.IsTrue(Physics.Raycast(trunkRay, out RaycastHit trunkHit, 50f, moveMask),
            "expected trunk shell to block the ray");
        Assert.AreSame(treeMc, trunkHit.collider, "trunk ray must hit solid bark collider");
    }

    static bool TryPickBakedTreeActor(Transform prefabRoot, string actorName, out Transform tree)
    {
        tree = null;
        foreach (Transform t in prefabRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != actorName)
                continue;
            var mc = t.GetComponent<MeshCollider>();
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            if (mc == null || mf == null || mr == null || mc.sharedMesh == null || mf.sharedMesh == null)
                continue;
            tree = t;
            return true;
        }
        return false;
    }

    static int FindSubmeshIndexByMaterialToken(Material[] materials, string token)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null)
                continue;
            if (materials[i].name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                return i;
        }
        return -1;
    }

    static Bounds ComputeSubmeshBounds(Mesh mesh, int submeshIndex)
    {
        int[] tris = mesh.GetTriangles(submeshIndex);
        if (tris == null || tris.Length == 0)
            return new Bounds();
        Vector3[] verts = mesh.vertices;
        Vector3 min = verts[tris[0]];
        Vector3 max = verts[tris[0]];
        for (int i = 1; i < tris.Length; i++)
        {
            Vector3 v = verts[tris[i]];
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        var b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    static Bounds TransformBounds(Transform t, Bounds local)
    {
        Vector3 c = local.center;
        Vector3 e = local.extents;
        Vector3 wMin = t.TransformPoint(c);
        Vector3 wMax = wMin;
        for (int xi = -1; xi <= 1; xi += 2)
        for (int yi = -1; yi <= 1; yi += 2)
        for (int zi = -1; zi <= 1; zi += 2)
        {
            Vector3 corner = t.TransformPoint(c + Vector3.Scale(e, new Vector3(xi, yi, zi)));
            wMin = Vector3.Min(wMin, corner);
            wMax = Vector3.Max(wMax, corner);
        }
        var b = new Bounds();
        b.SetMinMax(wMin, wMax);
        return b;
    }
}