using System;
using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2333 tile 18_14 (Orc newbie Pagrio temple): the committed Meta dump must carry
/// the retail compiled level BSP (<c>Model30</c> in <c>18_14.unr</c>) as
/// <c>CSG_Add</c> brushes. Authored-only BSP (BrushDump.java) leaves
/// <c>CSG_Subtract</c> volumes as carving shells; surfaces the map author drew on
/// those subtracts (exit ramp under the static-mesh stair flight, hall floor beside
/// the brazier columns) exist only on the compiled boundary
/// (<c>LevelBspDump.java</c> + <c>merge_level_bsp.py</c>).
///
/// Retail proof (18_14.unr Model30, <c>level_bsp.t3d</c> from
/// <c>tools/interlude/LevelBspDump.java</c>):
///  - <c>Brush13</c> lines 11110–11200+: twelve polygons including eight
///    <c>Rion_Orc_Village_T.rion_floor03</c> faces with local Z 1..184 UU (the
///    BSP ramp under the exit stairs).
///  - <c>Brush152</c> compiled floor03 faces beside the colonnade (four
///    renderable floor polygons in the merged dump).
/// </summary>
public sealed class OrcStartingTemple18_14BspEditModeTests
{
    static readonly HashSet<string> SkySubtractBrushes = new(StringComparer.Ordinal)
    {
        "Brush6", "Brush275",
    };

    static string TileDir => Path.Combine(
        Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
        "Assets", "Resources", "Data", "Maps", "18_14");
    static string Tile1814Path => Path.Combine(TileDir, "Meta", "18_14.t3d");

    static List<L2BspBrush> Load1814()
    {
        Assert.IsTrue(File.Exists(Tile1814Path), "missing dump " + Tile1814Path);
        return L2T3DBrushParser.ParseFile(Tile1814Path);
    }

    static double FaceArea(IReadOnlyList<Vector3> w)
    {
        if (w == null || w.Count < 3) return 0;
        double a = 0;
        for (int i = 1; i + 1 < w.Count; i++)
            a += Vector3.Cross(w[i] - w[0], w[i + 1] - w[0]).magnitude * 0.5;
        return a;
    }

    static Vector3[] WorldVerts(L2BspBrush brush, L2BspPoly poly)
    {
        Vector3 basePos = brush.position - brush.prePivot;
        var world = new Vector3[poly.vertices.Length];
        for (int i = 0; i < world.Length; i++) world[i] = basePos + poly.vertices[i];
        return world;
    }

    static L2BspBrush FindBrush(List<L2BspBrush> brushes, string name)
    {
        foreach (var b in brushes)
            if (string.Equals(b.name, name, StringComparison.Ordinal))
                return b;
        Assert.Fail("brush " + name + " missing from converted 18_14 dump");
        return null;
    }

    static GameObject LoadPrefab(string relUnderAssets)
    {
        string path = "Assets/Resources/Data/Maps/18_14/" + relUnderAssets;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(go, "missing prefab " + path);
        return go;
    }

    static int Floor03MaterialSlot(Material[] mats)
    {
        for (int i = 0; i < mats.Length; i++)
        {
            Assert.IsNotNull(mats[i], "BSP material slot " + i + " is null");
            if (mats[i].name.StartsWith("rion_floor03", StringComparison.Ordinal))
                return i;
        }
        Assert.Fail("Brushes.prefab has no rion_floor03 material submesh");
        return -1;
    }

    static Bounds Floor03SubmeshBounds(GameObject brushesPrefab)
    {
        var mf = brushesPrefab.GetComponentInChildren<MeshFilter>(true);
        var mr = brushesPrefab.GetComponentInChildren<MeshRenderer>(true);
        Assert.IsNotNull(mf, "Brushes.prefab has no MeshFilter");
        Assert.IsNotNull(mr, "Brushes.prefab has no MeshRenderer");
        Mesh mesh = mf.sharedMesh;
        Assert.IsNotNull(mesh, "Brushes.prefab MeshFilter has no mesh");
        int sub = Floor03MaterialSlot(mr.sharedMaterials);
        int[] tris = mesh.GetTriangles(sub);
        Assert.Greater(tris.Length, 0, "rion_floor03 submesh has no triangles");
        var verts = mesh.vertices;
        var b = new Bounds(verts[tris[0]], Vector3.zero);
        var seen = new HashSet<int>();
        for (int t = 0; t < tris.Length; t++)
        {
            int vi = tris[t];
            if (!seen.Add(vi)) continue;
            b.Encapsulate(verts[vi]);
        }
        return b;
    }

    static Bounds UeFloorBounds(L2BspBrush brush, string textureExact)
    {
        var ue = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        foreach (var p in brush.polygons)
        {
            if (p.texture != textureExact) continue;
            if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
            foreach (var v in WorldVerts(brush, p))
            {
                if (!any) { ue = new Bounds(v, Vector3.zero); any = true; }
                else ue.Encapsulate(v);
            }
        }
        Assert.IsTrue(any, brush.name + " has no renderable " + textureExact + " in dump");
        return ue;
    }

    static double RenderableFloor03Area(L2BspBrush b)
    {
        double area = 0;
        int n = 0;
        foreach (var p in b.polygons)
        {
            if (p.texture != "Rion_Orc_Village_T.rion_floor03") continue;
            if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
            if (!L2BspPolyFlags.IsBrushTextureRenderable(p.texture)) continue;
            area += FaceArea(WorldVerts(b, p));
            n++;
        }
        Assert.Greater(n, 0, b.name + " has no renderable rion_floor03");
        return area;
    }

    [Test]
    public void Dump_world_geometry_is_compiled_model30_not_authored_subtract_carve()
    {
        var brushes = Load1814();
        int worldSubtract = 0;
        int skySubtract = 0;
        foreach (var b in brushes)
        {
            if (!string.Equals(b.csgOper, L2BspCsgCarver.CsgSubtract, StringComparison.Ordinal))
                continue;
            if (SkySubtractBrushes.Contains(b.name)) skySubtract++;
            else worldSubtract++;
        }
        Assert.AreEqual(2, skySubtract, "sky room subtract shells Brush6 and Brush275 only");
        Assert.AreEqual(0, worldSubtract,
            "hall/temple subtract brushes must not ship as carve volumes; use compiled Model30 boundary");
    }

    [Test]
    public void Exit_stair_bsp_ramp_Brush13_present_in_compiled_dump()
    {
        var brushes = Load1814();
        var ramp = FindBrush(brushes, "Brush13");
        Assert.AreEqual(L2BspCsgCarver.CsgAdd, ramp.csgOper);
        Assert.AreEqual(12, ramp.polygons.Length, "Brush13 Model30 polygon count (ramp + caps)");

        int floor03 = 0;
        float zMin = float.MaxValue, zMax = float.MinValue;
        foreach (var p in ramp.polygons)
        {
            if (p.texture != "Rion_Orc_Village_T.rion_floor03") continue;
            if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
            floor03++;
            var w = WorldVerts(ramp, p);
            foreach (var v in w)
            {
                zMin = Mathf.Min(zMin, v.z);
                zMax = Mathf.Max(zMax, v.z);
            }
        }
        Assert.AreEqual(8, floor03, "Brush13 renderable rion_floor03 polygon count");
        Assert.Greater(zMax - zMin, 150f, "exit ramp must span ~183 UU in world Z (compiled stair foundation)");
        Assert.AreEqual(313068.0, RenderableFloor03Area(ramp), RenderableFloor03Area(ramp) * 0.01,
            "Brush13 renderable floor03 area (Model30 compiled boundary)");
    }

    [Test]
    public void Hall_exit_floor_beside_brazier_columns_Brush152_present()
    {
        var brushes = Load1814();
        var floor = FindBrush(brushes, "Brush152");
        Assert.AreEqual(L2BspCsgCarver.CsgAdd, floor.csgOper);
        Assert.AreEqual(4, floor.polygons.Length, "Brush152 Model30 polygon count");
        Assert.AreEqual(192294.0, RenderableFloor03Area(floor), RenderableFloor03Area(floor) * 0.01,
            "Brush152 colonnade exit floor area (Model30 compiled boundary)");
    }

    [Test]
    public void Baked_Brushes_Mesh_carries_exit_stair_ramp_from_Brush13()
    {
        var brushes = Load1814();
        var ramp = FindBrush(brushes, "Brush13");
        Bounds ueRamp = UeFloorBounds(ramp, "Rion_Orc_Village_T.rion_floor03");
        Assert.Greater(ueRamp.size.z, 150f, "dump Brush13 floor must span ~183 UU in UE Z before bake");

        GameObject prefab = LoadPrefab("Brushes.prefab");
        Assert.AreEqual(8, prefab.GetComponentInChildren<MeshRenderer>(true).gameObject.layer,
            "BSP must stay on Brush layer 8");

        Bounds bakedFloor = Floor03SubmeshBounds(prefab);
        Vector3 ueMin = ueRamp.min;
        Vector3 ueMax = ueRamp.max;
        Vector3 unityMin = VectorUtils.ConvertPosToUnity(ueMin);
        Vector3 unityMax = VectorUtils.ConvertPosToUnity(ueMax);
        var unityBox = new Bounds(
            (unityMin + unityMax) * 0.5f,
            new Vector3(
                Mathf.Abs(unityMax.x - unityMin.x) + 4f,
                Mathf.Abs(unityMax.y - unityMin.y) + 4f,
                Mathf.Abs(unityMax.z - unityMin.z) + 4f));

        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        int sub = Floor03MaterialSlot(prefab.GetComponentInChildren<MeshRenderer>(true).sharedMaterials);
        int[] tris = mf.sharedMesh.GetTriangles(sub);
        Vector3[] verts = mf.sharedMesh.vertices;
        float ymin = float.MaxValue, ymax = float.MinValue;
        int hits = 0;
        var used = new HashSet<int>();
        for (int i = 0; i < tris.Length; i++)
        {
            int vi = tris[i];
            if (!used.Add(vi)) continue;
            Vector3 w = verts[vi];
            if (!unityBox.Contains(w)) continue;
            hits++;
            ymin = Mathf.Min(ymin, w.y);
            ymax = Mathf.Max(ymax, w.y);
        }
        Assert.Greater(hits, 6, "baked floor03 vertices inside Brush13 exit ramp bounds");
        Assert.Greater(ymax - ymin, 150f * L2WorldUnits.UuToUnity,
            "baked mesh must preserve the ~183 UU vertical ramp under the static-mesh stairs");
        Assert.Greater(bakedFloor.size.y, 150f * L2WorldUnits.UuToUnity,
            "overall rion_floor03 submesh must include the stair ramp height");
    }

    [Test]
    public void Baked_Brushes_Mesh_carries_colonnade_exit_floor_from_Brush152()
    {
        var brushes = Load1814();
        var floorBrush = FindBrush(brushes, "Brush152");
        Bounds ueFloor = UeFloorBounds(floorBrush, "Rion_Orc_Village_T.rion_floor03");

        GameObject prefab = LoadPrefab("Brushes.prefab");
        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        int sub = Floor03MaterialSlot(prefab.GetComponentInChildren<MeshRenderer>(true).sharedMaterials);
        Vector3[] verts = mf.sharedMesh.vertices;
        int[] tris = mf.sharedMesh.GetTriangles(sub);

        Vector3 unityMin = VectorUtils.ConvertPosToUnity(ueFloor.min);
        Vector3 unityMax = VectorUtils.ConvertPosToUnity(ueFloor.max);
        var unityBox = new Bounds(
            (unityMin + unityMax) * 0.5f,
            new Vector3(
                Mathf.Abs(unityMax.x - unityMin.x) + 4f,
                Mathf.Abs(unityMax.y - unityMin.y) + 4f,
                Mathf.Abs(unityMax.z - unityMin.z) + 4f));

        int hits = 0;
        var used = new HashSet<int>();
        for (int i = 0; i < tris.Length; i++)
        {
            int vi = tris[i];
            if (!used.Add(vi)) continue;
            if (unityBox.Contains(verts[vi])) hits++;
        }
        Assert.Greater(hits, 4, "baked floor03 vertices inside Brush152 colonnade exit bounds");
        Assert.Greater(RenderableFloor03Area(floorBrush), 150000.0,
            "dump floor area sanity before bake");
    }
}