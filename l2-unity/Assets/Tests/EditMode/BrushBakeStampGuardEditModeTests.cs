using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2274: every committed Brushes_Mesh.asset must carry a bake stamp matching the
/// current Meta dump and the SHA-256 of the carver/resolver/builder sources
/// (any algorithm edit reddens this guard without a manual version bump). A
/// stale bake (pre-CSG legacy mesh) fails here by tile id and asset path;
/// rebake via Shnok/0.4. [Interlude] Rebake BSP brushes for tile...
/// </summary>
public sealed class BrushBakeStampGuardEditModeTests
{
    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    static string MapsRoot => Path.Combine(ProjectRoot, "Assets", "Resources", "Data", "Maps");

    static IEnumerable<string> BakedTiles()
    {
        var tiles = new List<string>();
        foreach (string meshPath in Directory.EnumerateFiles(MapsRoot, "Brushes_Mesh.asset", SearchOption.AllDirectories))
        {
            string tile = Path.GetFileName(Path.GetDirectoryName(meshPath));
            string t3d = Path.Combine(MapsRoot, tile, "Meta", tile + ".t3d");
            Assert.IsTrue(File.Exists(t3d),
                "tile " + tile + ": Brushes_Mesh.asset at '" + meshPath + "' has no Meta dump at '" + t3d + "'");
            tiles.Add(tile);
        }
        tiles.Sort(StringComparer.Ordinal);
        return tiles;
    }

    [Test]
    public void Every_committed_brush_bake_matches_current_carver_and_dump()
    {
        var failures = new List<string>();
        foreach (string tile in BakedTiles())
        {
            string folder = "Assets/Resources/Data/Maps/" + tile;
            string t3dAbs = Path.Combine(MapsRoot, tile, "Meta", tile + ".t3d");
            var brushes = L2T3DBrushParser.ParseFile(t3dAbs);
            string reason = L2BspBrushBakeStamp.StaleReason(folder, brushes, ProjectRoot);
            if (reason != null)
                failures.Add(tile + " (" + folder + "/Brushes_Mesh.asset): " + reason);
        }
        Assert.IsEmpty(failures,
            "Stale brush bakes (rebake via Shnok/0.4. [Interlude] Rebake BSP brushes for tile...):\n" + string.Join("\n", failures));
    }

    [Test]
    public void Stamp_build_parse_roundtrip_preserves_hash_and_order()
    {
        var brushes = new List<L2BspBrush>
        {
            new L2BspBrush
            {
                name = "Brush1", csgOper = L2BspCsgCarver.CsgAdd,
                polygons = new[] { new L2BspPoly { texture = "Oren_DEV_T.DE_V_floor01" } }
            },
            new L2BspBrush
            {
                name = "Brush2", csgOper = L2BspCsgCarver.CsgSubtract,
                polygons = new[] { new L2BspPoly { texture = "sylen_temple_t.oren_sylen_001_1" } }
            }
        };
        var stamp = L2BspBrushBakeStamp.BuildStamp(brushes, ProjectRoot);
        Assert.AreEqual(2, stamp.BrushCount);
        Assert.AreEqual(1, stamp.SubtractBrushCount);
        Assert.IsNotEmpty(stamp.AlgorithmSha256);
        var parsed = L2BspBrushBakeStamp.Parse(L2BspBrushBakeStamp.Format(stamp), "roundtrip.stamp.txt");
        Assert.AreEqual(stamp.BrushesSha256, parsed.BrushesSha256);
        Assert.AreEqual(stamp.CsgOrder, parsed.CsgOrder);
        Assert.AreEqual(stamp.AlgorithmSha256, parsed.AlgorithmSha256);
        Assert.AreEqual(L2BspBrushBakeStamp.WindingEmitterVersion, stamp.WindingEmitterVersion);
        Assert.AreEqual(L2BspBrushBakeStamp.WindingEmitterVersion, parsed.WindingEmitterVersion);
    }

    [Test]
    public void Stamp_without_winding_emitter_version_is_stale()
    {
        var brushes = new List<L2BspBrush>
        {
            new L2BspBrush
            {
                name = "Brush1", csgOper = L2BspCsgCarver.CsgAdd,
                polygons = new[] { new L2BspPoly { texture = "Oren_DEV_T.DE_V_floor01" } }
            }
        };
        var stamp = L2BspBrushBakeStamp.BuildStamp(brushes, ProjectRoot);
        string legacy = L2BspBrushBakeStamp.Format(stamp).Replace(
            "windingEmitterVersion=" + stamp.WindingEmitterVersion + "\n",
            "");
        var parsed = L2BspBrushBakeStamp.Parse(legacy, "legacy.stamp.txt");
        Assert.AreEqual(0, parsed.WindingEmitterVersion,
            "stamps written before windingEmitterVersion default to 0 when the line is absent");
    }

    [Test]
    public void Stamp_hash_changes_when_brush_order_changes()
    {
        var a = new List<L2BspBrush>
        {
            new L2BspBrush { name = "Brush1", csgOper = L2BspCsgCarver.CsgAdd, polygons = new[] { new L2BspPoly { texture = "T.A" } } },
            new L2BspBrush { name = "Brush2", csgOper = L2BspCsgCarver.CsgSubtract, polygons = new[] { new L2BspPoly { texture = "T.B" } } }
        };
        var swapped = new List<L2BspBrush> { a[1], a[0] };
        Assert.AreNotEqual(
            L2BspBrushBakeStamp.ComputeBrushesSha256(a),
            L2BspBrushBakeStamp.ComputeBrushesSha256(swapped));
    }
}
