using System;
using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2617 Dion Castle Town (<c>20_22</c>) ground and compiled BSP floor regression tests:
/// - The terrain sheet prefab (<c>20_22.prefab</c>) is baked at <see cref="L2Ue2Terrain.UnityCorner"/>
///   and carries a valid mesh + collider covering Dion Castle Town.
/// - The tile meta dump (<c>Meta/20_22.t3d</c>) carries the compiled retail level BSP
///   (<c>Model188</c> from <c>20_22.unr</c>), including town and castle floor surfaces.
/// - <c>Brushes.prefab</c> ships a non-empty <c>Brushes_Mesh.asset</c> with MeshRenderer,
///   MeshCollider, non-null materials (including <c>di_floor01</c>, <c>interior_B_floor03</c>,
///   <c>GL_CA_floortile</c>), and a fresh bake stamp.
/// </summary>
public sealed class Dion20_22GroundAndBspEditModeTests
{
    const string TileId = "20_22";
    const string TileAssetFolder = "Assets/Resources/Data/Maps/20_22";

    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string T3dPath => Path.Combine(ProjectRoot, "Assets", "Resources", "Data", "Maps", TileId, "Meta", TileId + ".t3d");

    [Test]
    public void Dion_20_22_terrain_prefab_is_baked_at_terraininfo_world_corner_with_mesh_and_collider()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TileAssetFolder + "/" + TileId + ".prefab");
        Assert.IsNotNull(prefab, "missing 20_22.prefab");

        Vector3 expectedCorner = MapTileTerrainSheetPlacement.RequireUnityCorner(TileId);
        Vector3 actualPos = prefab.transform.localPosition;
        Assert.LessOrEqual(Vector3.Distance(actualPos, expectedCorner), 0.05f,
            "20_22.prefab localPosition " + actualPos + " drifts from TerrainInfo0 UnityCorner " + expectedCorner);

        var mf = prefab.GetComponent<MeshFilter>();
        var mr = prefab.GetComponent<MeshRenderer>();
        var mc = prefab.GetComponent<MeshCollider>();
        Assert.IsNotNull(mf, "20_22.prefab missing MeshFilter");
        Assert.IsNotNull(mr, "20_22.prefab missing MeshRenderer");
        Assert.IsNotNull(mc, "20_22.prefab missing MeshCollider");
        Assert.IsNotNull(mf.sharedMesh, "20_22.prefab MeshFilter.sharedMesh is null");
        Assert.AreSame(mf.sharedMesh, mc.sharedMesh, "20_22.prefab MeshCollider must share the terrain mesh");
        Assert.Greater(mf.sharedMesh.vertexCount, 60000, "20_22_Mesh vertexCount unexpectedly low");
        Assert.Greater(mf.sharedMesh.triangles.Length, 380000, "20_22_Mesh triangle index count unexpectedly low");
        Assert.IsNotNull(mr.sharedMaterial, "20_22.prefab MeshRenderer.sharedMaterial is null");
    }

    [Test]
    public void Dion_20_22_t3d_carries_compiled_Model188_world_bsp_brushes()
    {
        Assert.IsTrue(File.Exists(T3dPath), "missing " + T3dPath);
        List<L2BspBrush> brushes = L2T3DBrushParser.ParseFile(T3dPath);
        Assert.GreaterOrEqual(brushes.Count, 160,
            "20_22.t3d must include compiled Model188 world BSP brushes (got " + brushes.Count + ")");

        int diFloorPolys = 0;
        int interiorFloorPolys = 0;
        int castleFloorPolys = 0;
        for (int i = 0; i < brushes.Count; i++)
        {
            L2BspBrush b = brushes[i];
            if (b == null || b.polygons == null) continue;
            for (int p = 0; p < b.polygons.Length; p++)
            {
                string tex = b.polygons[p].texture;
                if (string.IsNullOrEmpty(tex)) continue;
                if (tex.IndexOf("di_floor01", StringComparison.OrdinalIgnoreCase) >= 0) diFloorPolys++;
                else if (tex.IndexOf("interior_B_floor03", StringComparison.OrdinalIgnoreCase) >= 0) interiorFloorPolys++;
                else if (tex.IndexOf("GL_CA_floortile", StringComparison.OrdinalIgnoreCase) >= 0) castleFloorPolys++;
            }
        }

        Assert.Greater(diFloorPolys, 0, "expected Dion town di_floor01 compiled BSP polygons");
        Assert.Greater(interiorFloorPolys, 0, "expected Dion interior_B_floor03 compiled BSP polygons");
        Assert.Greater(castleFloorPolys, 0, "expected Dion castle GL_CA_floortile compiled BSP polygons");
    }

    [Test]
    public void Dion_20_22_brushes_prefab_has_mesh_collider_floor_materials_and_fresh_stamp()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TileAssetFolder + "/Brushes.prefab");
        Assert.IsNotNull(prefab, "missing 20_22/Brushes.prefab");

        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
        var mc = prefab.GetComponentInChildren<MeshCollider>(true);
        Assert.IsNotNull(mf, "20_22 Brushes.prefab missing MeshFilter");
        Assert.IsNotNull(mr, "20_22 Brushes.prefab missing MeshRenderer");
        Assert.IsNotNull(mc, "20_22 Brushes.prefab missing MeshCollider");
        Assert.IsNotNull(mf.sharedMesh, "20_22 Brushes.prefab MeshFilter.sharedMesh is null");
        Assert.IsNotNull(mc.sharedMesh, "20_22 Brushes.prefab MeshCollider.sharedMesh is null");
        Assert.Greater(mf.sharedMesh.vertexCount, 5000, "20_22 Brushes_Mesh vertex count unexpectedly low");
        Assert.Greater(mf.sharedMesh.subMeshCount, 20, "20_22 Brushes_Mesh subMesh count unexpectedly low");

        Material[] mats = mr.sharedMaterials;
        Assert.AreEqual(mf.sharedMesh.subMeshCount, mats.Length, "material count must match subMeshCount");
        bool hasDiFloor = false;
        bool hasInteriorFloor = false;
        bool hasCastleFloor = false;
        for (int i = 0; i < mats.Length; i++)
        {
            Assert.IsNotNull(mats[i], "20_22 Brushes.prefab material slot " + i + " is null");
            if (mats[i].name.IndexOf("di_floor01", StringComparison.OrdinalIgnoreCase) >= 0) hasDiFloor = true;
            if (mats[i].name.IndexOf("interior_B_floor03", StringComparison.OrdinalIgnoreCase) >= 0) hasInteriorFloor = true;
            if (mats[i].name.IndexOf("GL_CA_floortile", StringComparison.OrdinalIgnoreCase) >= 0) hasCastleFloor = true;
        }
        Assert.IsTrue(hasDiFloor, "20_22 Brushes.prefab missing di_floor01 floor material");
        Assert.IsTrue(hasInteriorFloor, "20_22 Brushes.prefab missing interior_B_floor03 floor material");
        Assert.IsTrue(hasCastleFloor, "20_22 Brushes.prefab missing GL_CA_floortile floor material");

        List<L2BspBrush> brushes = L2T3DBrushParser.ParseFile(T3dPath);
        string stale = L2BspBrushBakeStamp.StaleReason(TileAssetFolder, brushes, ProjectRoot);
        Assert.IsNull(stale, "20_22 Brushes bake stamp is stale: " + stale);
    }
}
