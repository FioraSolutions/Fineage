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
}