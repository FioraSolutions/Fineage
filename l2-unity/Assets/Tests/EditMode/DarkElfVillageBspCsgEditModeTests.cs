using System;
using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2274 20_18 (Dark Elf Village): the committed Meta dump now carries the
/// retail pre-compiled level BSP (<c>Model500</c> in
/// <c>20_18.unr</c>) as <c>CSG_Add</c> brushes — UnrealEd already applied
/// every additive/subtractive operation at build time, so the dump's
/// polygons ARE the final boundary. Sequential re-carving of the raw
/// brushes was measured defective on this tile (plaza floors carved away,
/// descent tunnel sealed by transversal walls, cave ceiling clipped), so
/// this fixture asserts the Model500 invariants directly on the converted
/// dump, and keeps the plane-split carver covered by synthetic fixtures
/// only. The carver itself is unchanged and still guards every other tile.
///
/// Converted-dump invariants asserted here (UE coords X east / Y north /
/// Z up; spawn 28295,11063,-4224):
///  - 129 brushes, all CSG_Add, zero subtracts; Brush279/Brush281 (sky)
///    first, then 127 Model500 actor groups.
///  - 1,661 polygons total: 55 sky (Brush279 54 + Brush281 1) + 1,606
///    Model500 polygons with renderable UE2 PolyFlags (no texture heuristics).
///  - Plaza floors intact: DE_V_floor01 area 43,324,663 UU² (423 polys) +
///    DE_V_floor02 2,838,756 UU² (35 polys) — the full compiled surface.
///  - Brush152 west plane X=26328 fragments total 900,881 UU² (the doorway
///    openings are already cut into the compiled surface) and the spawn
///    ceiling poly at Z=-2999 covering the spawn point is present whole.
///  - Every Model500 polygon's Newell winding agrees with its stored
///    normal (min cosine &gt; 0.999) — no inverted faces.
///  - Exit-stair foundation Brush13/16/5 present with their Model500 areas.
///  - The stepped flight itself stays StaticMeshActors in
///    StaticMeshes.prefab (layer 7); the BSP ramp stays on layer 8.
/// </summary>
public sealed class DarkElfVillageBspCsgEditModeTests
{
    static string TileDir => Path.Combine(
        Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
        "Assets", "Resources", "Data", "Maps", "20_18");
    static string Tile2018Path => Path.Combine(TileDir, "Meta", "20_18.t3d");

    static List<L2BspBrush> Load2018()
    {
        Assert.IsTrue(File.Exists(Tile2018Path), "missing dump " + Tile2018Path);
        return L2T3DBrushParser.ParseFile(Tile2018Path);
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

    static double PiecesArea(List<Vector3[]> pieces, Vector3 basePos)
    {
        double a = 0;
        if (pieces == null) return 0;
        foreach (var piece in pieces)
        {
            if (piece == null) continue;
            var world = new Vector3[piece.Length];
            for (int i = 0; i < piece.Length; i++) world[i] = basePos + piece[i];
            a += FaceArea(world);
        }
        return a;
    }

    static L2BspBrush FindBrush(List<L2BspBrush> brushes, string name)
    {
        foreach (var b in brushes)
            if (string.Equals(b.name, name, StringComparison.Ordinal))
                return b;
        Assert.Fail("brush " + name + " missing from converted 20_18 dump");
        return null;
    }

    // ---- Model500 dump invariants -------------------------------------------

    [Test]
    public void Dump_is_pure_compiled_model500_with_sky_first()
    {
        var brushes = Load2018();
        Assert.AreEqual(129, brushes.Count, "converted dump brush count");
        Assert.AreEqual("Brush279", brushes[0].name, "sky Brush279 must stay first (BuildSkyFromT3d)");
        Assert.AreEqual("Brush281", brushes[1].name, "sky Brush281 second");
        int polys = 0;
        foreach (var b in brushes)
        {
            Assert.AreEqual(L2BspCsgCarver.CsgAdd, b.csgOper,
                b.name + " must be CSG_Add in the compiled dump (no sequential carve)");
            Assert.IsTrue(b.position != Vector3.zero, b.name + " at origin would be dropped by the builder");
            polys += b.polygons != null ? b.polygons.Length : 0;
        }
        Assert.AreEqual(1661, polys, "55 sky + 1606 Model500 polygons");
    }

    [Test]
    public void Plaza_floors_are_intact_full_compiled_area()
    {
        var brushes = Load2018();
        double floor01 = 0, floor02 = 0;
        int n01 = 0, n02 = 0;
        foreach (var b in brushes)
        {
            if (b.name == "Brush279" || b.name == "Brush281") continue;
            foreach (var p in b.polygons)
            {
                if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(p.texture)) continue;
                double a = FaceArea(WorldVerts(b, p));
                if (p.texture == "Oren_DEV_T.DE_V_floor01") { floor01 += a; n01++; }
                else if (p.texture == "Oren_DEV_T.DE_V_floor02") { floor02 += a; n02++; }
            }
        }
        Assert.AreEqual(423, n01, "DE_V_floor01 polygon count");
        Assert.AreEqual(35, n02, "DE_V_floor02 polygon count");
        // Full compiled coverage (measured on Model500): the sequential
        // carver lost >54% of Brush315's floor to Brush377; the compiled
        // surface keeps every UU². 1% tolerance for float rebuild noise.
        Assert.AreEqual(43324663.0, floor01, floor01 * 0.01,
            "DE_V_floor01 area must be the full compiled 43.32M UU^2");
        Assert.AreEqual(2838756.0, floor02, floor02 * 0.01,
            "DE_V_floor02 area must be the full compiled 2.84M UU^2");
    }

    [Test]
    public void Spawn_room_west_plane_and_ceiling_are_compiled_whole()
    {
        var brushes = Load2018();
        var temple = FindBrush(brushes, "Brush152");
        Assert.AreEqual(46, temple.polygons.Length, "Brush152 Model500 polygon count");

        double west = 0;
        int westCount = 0;
        double ceilingCoveringSpawn = 0;
        foreach (var p in temple.polygons)
        {
            var w = WorldVerts(temple, p);
            bool allWest = true, allCeiling = true;
            foreach (var v in w)
            {
                if (Mathf.Abs(v.x - 26328f) > 1.5f) allWest = false;
                if (Mathf.Abs(v.z + 2999f) > 2f) allCeiling = false;
            }
            if (allWest && p.normal.x < -0.99f) { west += FaceArea(w); westCount++; }
            if (allCeiling && p.normal.z > 0.99f)
            {
                float minX = float.MaxValue, maxX = float.MinValue;
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var v in w)
                {
                    minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                    minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                }
                const float spawnX = 28295f, spawnY = 11063f;
                if (spawnX > minX && spawnX < maxX && spawnY > minY && spawnY < maxY)
                    ceilingCoveringSpawn += FaceArea(w);
            }
        }
        // The compiled west plane: 7 surviving fragments totalling
        // 900,881 UU² — the corridor/doorway openings are already cut out
        // of the surface. (The raw face was 920*1271 = 1,169,320 UU²; the
        // openings retail cut total the difference.)
        Assert.AreEqual(7, westCount, "Brush152 west-plane fragment count");
        Assert.AreEqual(900881.0, west, west * 0.01,
            "Brush152 west plane (X=26328) compiled fragment area");
        // Spawn ceiling: the Z=-2999 poly covering (28295,11063) present
        // whole at 1,817,088 UU² — sequential carving clipped holes in it.
        Assert.AreEqual(1817088.0, ceilingCoveringSpawn, ceilingCoveringSpawn * 0.01,
            "spawn-cave ceiling over the Shilen statue must be closed");
    }

    [Test]
    public void Model500_polygon_windings_agree_with_stored_normals()
    {
        var brushes = Load2018();
        int checkedPolys = 0;
        foreach (var b in brushes)
        {
            if (b.name == "Brush279" || b.name == "Brush281") continue;
            foreach (var p in b.polygons)
            {
                if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(p.texture)) continue;
                var w = WorldVerts(b, p);
                // Newell normal from world winding.
                Vector3 n = Vector3.zero;
                for (int i = 0; i < w.Length; i++)
                {
                    Vector3 a = w[i], c = w[(i + 1) % w.Length];
                    n.x += (a.y - c.y) * (a.z + c.z);
                    n.y += (a.z - c.z) * (a.x + c.x);
                    n.z += (a.x - c.x) * (a.y + c.y);
                }
                Assert.Greater(n.magnitude, 0f, b.name + " degenerate polygon " + p.texture);
                float cos = Vector3.Dot(n.normalized, p.normal.normalized);
                Assert.Greater(cos, 0.999f,
                    b.name + " " + p.texture + " winding/normal disagree, cos=" + cos.ToString("0.0000"));
                checkedPolys++;
            }
        }
        Assert.AreEqual(1594, checkedPolys, "every Model500 renderable polygon checked");
    }

    [Test]
    public void Exit_stair_foundation_is_present_in_compiled_dump()
    {
        var brushes = Load2018();
        var expected = new Dictionary<string, double>
        {
            { "Brush13", 478724.0 },
            { "Brush16", 326197.9 },
            { "Brush5", 326197.9 },
        };
        foreach (var pair in expected)
        {
            var b = FindBrush(brushes, pair.Key);
            Assert.AreEqual(3, b.polygons.Length, pair.Key + " Model500 polygon count");
            double area = 0;
            foreach (var p in b.polygons) area += FaceArea(WorldVerts(b, p));
            Assert.AreEqual(pair.Value, area, area * 0.01,
                pair.Key + " compiled foundation area (ramp under the static-mesh flight)");
        }
    }

    // ---- Plane-split carver: synthetic fixtures only -------------------------
    // The 20_18 dump no longer exercises sequential carving (it is the
    // compiled boundary), but the carver still bakes every other tile, so
    // its algorithm stays covered here on synthetic brushes.

    [Test]
    public void Diagonal_wall_face_is_carved_not_skipped()
    {
        // Synthetic diagonal doorway: a 45-degree wall quad crossed by a box
        // subtract. TryAxisRect rejected the quad whole (old carver returned it
        // uncut); plane splitting must leave the outside fragments only.
        var add = BoxBrush("DiagWall", L2BspCsgCarver.CsgAdd, 0, 0, 0,
            new Vector3(0, 0, 0), new Vector3(1000, 1000, 1000));
        add.polygons[1].vertices = new[]
        {
            new Vector3(0, 1000, 0), new Vector3(1000, 1000, 1000),
            new Vector3(1000, 1000, 0), new Vector3(0, 1000, 1000)
        };
        var sub = BoxBrush("DoorCut", L2BspCsgCarver.CsgSubtract, 400, 0, 400,
            new Vector3(400, 900, 400), new Vector3(600, 1100, 600));
        var subtracts = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(sub, subtracts, "diag");
        var pieces = L2BspCsgCarver.CarveFacePieces(add, add.polygons[1], Vector3.zero,
            new List<L2BspPortalRect>(), subtracts);
        Assert.IsNotNull(pieces);
        double orig = FaceArea(add.polygons[1].vertices);
        double kept = PiecesArea(pieces, Vector3.zero);
        Assert.Less(kept, orig * 0.99, "diagonal face was not carved at all (kept " + kept + "/" + orig + ")");
        Assert.Greater(kept, orig * 0.5, "diagonal carve removed too much: " + kept + "/" + orig);
    }

    [Test]
    public void Wedge_subtract_cuts_with_sloped_top_not_aabb_top()
    {
        // Wedge subtract (like the 20_18 corridor wedges): sloped top plane.
        // A wall face inside the wedge slab loses exactly the wedge profile;
        // a face outside the slab is untouched. The AABB version cut by the
        // wedge's full top.
        var wall = BoxBrush("Wall", L2BspCsgCarver.CsgAdd, 0, 0, 0,
            new Vector3(0, 0, 0), new Vector3(2000, 2000, 2000));
        // Wedge prism across X 0..2000, Y 900..1100, top sloping Z = 1000 + X/2.
        var wedge = new L2BspBrush
        {
            name = "WedgeCut",
            csgOper = L2BspCsgCarver.CsgSubtract,
            // Non-zero position: a zero-position subtract is (correctly)
            // unusable in production and would never become a volume.
            position = new Vector3(1, 1, 1),
            prePivot = Vector3.zero,
            polyFlags = new[] { "PF_Default" },
            polygons = new[]
            {
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(0, 900, 0), new Vector3(2000, 900, 0),
                    new Vector3(2000, 1100, 0), new Vector3(0, 1100, 0)),
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(0, 1100, 0), new Vector3(2000, 1100, 0),
                    new Vector3(2000, 1100, 2000), new Vector3(0, 1100, 1000)),
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(0, 900, 0), new Vector3(0, 1100, 0),
                    new Vector3(0, 1100, 1000), new Vector3(0, 900, 1000)),
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(2000, 900, 0), new Vector3(2000, 1100, 0),
                    new Vector3(2000, 1100, 2000), new Vector3(2000, 900, 2000)),
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(0, 900, 0), new Vector3(2000, 900, 0),
                    new Vector3(2000, 900, 2000), new Vector3(0, 900, 1000)),
                Quad("sylen_temple_t.oren_sylen_in008",
                    new Vector3(0, 900, 1000), new Vector3(0, 1100, 1000),
                    new Vector3(2000, 1100, 2000), new Vector3(2000, 900, 2000))
            }
        };
        var subtracts = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(wedge, subtracts, "wedge");
        var face = wall.polygons[1];
        double orig = FaceArea(face.vertices);
        // Face outside the wedge's Y slab: untouched.
        var pieces = L2BspCsgCarver.CarveFacePieces(wall, face, Vector3.zero,
            new List<L2BspPortalRect>(), subtracts);
        Assert.Greater(PiecesArea(pieces, Vector3.zero), orig * 0.999,
            "wedge AABB over-carved a face outside the wedge slab");
        // Face inside the slab: removed profile is the trapezoid under
        // Z=1000+X/2 over X 0..2000 -> area 2000*(1000+2000)/2 = 3,000,000 of
        // 4,000,000, so exactly 25% remains (AABB top would keep 0%).
        var shifted = new L2BspPoly
        {
            texture = face.texture,
            polyFlags = face.polyFlags,
            origin = face.origin,
            textureU = face.textureU,
            textureV = face.textureV,
            vertices = new[]
            {
                new Vector3(0, 1000, 0), new Vector3(2000, 1000, 0),
                new Vector3(2000, 1000, 2000), new Vector3(0, 1000, 2000)
            }
        };
        var cut = L2BspCsgCarver.CarveFacePieces(wall, shifted, Vector3.zero,
            new List<L2BspPortalRect>(), subtracts);
        double kept2 = PiecesArea(cut, Vector3.zero);
        Assert.AreEqual(0.25, kept2 / orig, 0.02,
            "wedge slope carve kept fraction wrong: " + (kept2 / orig).ToString("0.000"));
    }

    [Test]
    public void Nonconvex_subtract_brush_throws_with_name_and_tile()
    {
        // L-shaped (non-convex) subtract prism must throw, naming brush + tile.
        // Closed L-prism: footprint (0,0)-(100,0)-(100,50)-(50,50)-(50,100)-(0,100)
        // extruded Z 0..100. The reflex edge at (50,50) makes it non-convex:
        // vertices of one leg lie far outside the opposite leg's face plane.
        Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        var bad = new L2BspBrush
        {
            name = "LShapeCut",
            csgOper = L2BspCsgCarver.CsgSubtract,
            position = new Vector3(1, 1, 1),
            prePivot = Vector3.zero,
            polyFlags = new[] { "PF_Default" },
            polygons = new[]
            {
                Quad("T.A", V(0,0,0), V(100,0,0), V(100,50,0), V(50,50,0), V(50,100,0), V(0,100,0)),
                Quad("T.A", V(0,0,100), V(0,100,100), V(50,100,100), V(50,50,100), V(100,50,100), V(100,0,100)),
                Quad("T.A", V(0,0,0), V(0,100,0), V(0,100,100), V(0,0,100)),
                Quad("T.A", V(0,0,0), V(0,0,100), V(100,0,100), V(100,0,0)),
                Quad("T.A", V(100,0,0), V(100,0,100), V(100,50,100), V(100,50,0)),
                Quad("T.A", V(50,50,0), V(100,50,0), V(100,50,100), V(50,50,100)),
                Quad("T.A", V(0,100,0), V(50,100,0), V(50,100,100), V(0,100,100)),
                Quad("T.A", V(50,50,0), V(50,100,0), V(50,100,100), V(50,50,100))
            }
        };
        var ex = Assert.Throws<InvalidDataException>(() =>
            L2BspCsgCarver.AccumulateSubtract(bad, new List<L2BspSubtractVolume>(), "99_99"));
        StringAssert.Contains("LShapeCut", ex.Message);
        StringAssert.Contains("99_99", ex.Message);
    }

    [Test]
    public void World_shell_subtract_is_excluded_by_rule_not_position_accident()
    {
        // Synthetic world shell: CSG_Subtract spanning exactly the UE2
        // world X bound +-327680 (the "subtract the whole world" portal
        // shell, e.g. 21_18 Brush5). It must never become a carve volume;
        // exclusion is by the exact-bound rule, not by position==zero and
        // not by a span threshold. A normal subtract IS kept.
        var shell = BoxBrush("WorldShell", L2BspCsgCarver.CsgSubtract, 0, 0, 0,
            new Vector3(-327680, -262144, -16384), new Vector3(327680, 262144, 16384));
        var subtracts = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(shell, subtracts, "20_18");
        Assert.IsEmpty(subtracts, "world-shell subtract must not become a carve volume");
        Assert.IsTrue(L2BspCsgCarver.IsWorldShellSubtract(shell), "exact +-327680 shell must classify as world shell");

        var normalBrush = BoxBrush("DoorCut", L2BspCsgCarver.CsgSubtract, 400, 400, 400,
            new Vector3(400, 400, 400), new Vector3(600, 600, 600));
        var normal = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(normalBrush, normal, "20_18");
        Assert.AreEqual(1, normal.Count, "normal subtract must be accumulated");
    }

    [Test]
    public void Large_subtract_below_world_bound_carves_normally()
    {
        // A subtract with span 100000 UU is large but NOT the world shell
        // (its world X bounds are not exactly +-327680): the exact-bound
        // rule must keep it as a normal carve volume. The old
        // span>60000 heuristic wrongly excluded such brushes.
        var big = BoxBrush("BigCut", L2BspCsgCarver.CsgSubtract, 0, 0, 0,
            new Vector3(-50000, -50000, -50000), new Vector3(50000, 50000, 50000));
        Assert.IsFalse(L2BspCsgCarver.IsWorldShellSubtract(big),
            "span-100000 subtract below the world bound is not the shell");
        var volumes = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(big, volumes, "20_18");
        Assert.AreEqual(1, volumes.Count, "large non-shell subtract must carve normally");
    }

    [Test]
    public void Near_miss_world_shell_throws_naming_brush_and_tile()
    {
        // One bound past +-327680 but not exactly the shell pair: an
        // authoring/dump error. AccumulateSubtract must throw (naming the
        // brush and tile), never silently skip it as a shell and never
        // carve the whole tile away with it.
        var nearMiss = BoxBrush("NearShell", L2BspCsgCarver.CsgSubtract, 0, 0, 0,
            new Vector3(-400000, -262144, -16384), new Vector3(327680, 262144, 16384));
        Assert.IsFalse(L2BspCsgCarver.IsWorldShellSubtract(nearMiss),
            "past-bound brush is not the exact shell");
        var ex = Assert.Throws<InvalidDataException>(() =>
            L2BspCsgCarver.AccumulateSubtract(nearMiss, new List<L2BspSubtractVolume>(), "21_18"));
        StringAssert.Contains("NearShell", ex.Message);
        StringAssert.Contains("21_18", ex.Message);
    }

    [Test]
    public void CsG_order_subtract_after_add_does_not_cut_earlier_add()
    {
        // UE2 CSG order: a subtract cuts only additive geometry BEFORE it.
        // The builder accumulation for an add brush collects later subtracts
        // only; an earlier add is shielded from a later-listed subtract
        // standing before it in the list. Identity carve for shielded face.
        var early = BoxBrush("EarlyAdd", L2BspCsgCarver.CsgAdd, 500, 500, 500,
            new Vector3(0, 0, 0), new Vector3(1000, 1000, 1000));
        // BoxBrush bakes position==(500,500,500) into its verts via lo/hi
        // (world = pos + local), so lo/hi are LOCAL offsets from it: the
        // volume spans world X 400..600, Y 900..1100, Z 400..600.
        var lateSub = BoxBrush("LateCut", L2BspCsgCarver.CsgSubtract, 500, 500, 500,
            new Vector3(-100, 400, -100), new Vector3(100, 600, 100));
        // Face of the early add crossed by the subtract volume if applied.
        var face = new L2BspPoly
        {
            texture = "T.A",
            polyFlags = new[] { "PF_Default" },
            origin = Vector3.zero,
            textureU = Vector3.right * 128f,
            textureV = Vector3.forward * 128f,
            normal = Vector3.forward,
            vertices = new[]
            {
                new Vector3(0, 950, 0), new Vector3(1000, 950, 0),
                new Vector3(1000, 950, 1000), new Vector3(0, 950, 1000)
            }
        };
        // Shielded: no later subtracts (subtract stands before the add).
        var shielded = new List<L2BspSubtractVolume>();
        var pieces = L2BspCsgCarver.CarveFacePieces(early, face, Vector3.zero,
            new List<L2BspPortalRect>(), shielded);
        Assert.AreEqual(FaceArea(face.vertices), PiecesArea(pieces, Vector3.zero), 1.0,
            "face with no later subtracts must survive whole");
        // Unshielded control: same face through the subtract loses area.
        var unshielded = new List<L2BspSubtractVolume>();
        L2BspCsgCarver.AccumulateSubtract(lateSub, unshielded, "order");
        var cut = L2BspCsgCarver.CarveFacePieces(early, face, Vector3.zero,
            new List<L2BspPortalRect>(), unshielded);
        Assert.Less(PiecesArea(cut, Vector3.zero), FaceArea(face.vertices) * 0.99,
            "control: the same subtract must cut when it stands later");
    }

    // ---- Cave-exit stairs: static-mesh flight + BSP foundation ---------------

    const string Tile2018Dir = "Assets/Resources/Data/Maps/20_18";
    const string SylenPackage = "sylen_temple_s";

    static GameObject LoadPrefab(string relPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(relPath);
        Assert.IsNotNull(prefab, "missing prefab asset " + relPath);
        return prefab;
    }

    static Transform[] FindByName(GameObject root, string exactName)
    {
        var list = new List<Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, exactName, StringComparison.Ordinal))
                list.Add(t);
        return list.ToArray();
    }

    /// <summary>
    /// #2274 cave-exit stairs (20_18): the stepped flight is NOT BSP. UE2 places
    /// it as StaticMeshActors of package <c>sylen_temple_s</c>
    /// (<c>sylentemple_ent_stair</c> ×2, <c>sylentemple_ent_stair02</c> ×2,
    /// <c>sylentemple_side_stair</c> ×4), which live in
    /// <c>StaticMeshes.prefab</c> on layer 7 (StaticMesh), separate from
    /// <c>Brushes.prefab</c> on layer 8 (Brush) that holds the compiled
    /// Brush13/16/5 ramp foundation. If either half loses its mesh,
    /// material, collider, or active flag the exit stairs disappear or
    /// become non-walkable; the test fails with the concrete actor.
    ///
    /// Submesh slots are resolved by MATERIAL NAME (never by fixed index):
    /// the Model500 bake emits 17 materials in first-appearance order
    /// (oren_sylen_ai_004, oren_sylen_in016, oren_sylen_001_1 among them),
    /// so an index-pinned assertion would break on the next reorder.
    /// </summary>
    [Test]
    public void Cave_exit_stairs_exist_as_static_meshes_and_bsp_foundation()
    {
        // ---- 1. StaticMeshActor steps (the visible flight) ----
        GameObject staticMeshes = LoadPrefab(Tile2018Dir + "/StaticMeshes.prefab");
        var expected = new Dictionary<string, int>
        {
            { SylenPackage + ".sylentemple_ent_stair", 2 },
            { SylenPackage + ".sylentemple_ent_stair02", 2 },
            { SylenPackage + ".sylentemple_side_stair", 4 },
        };
        foreach (var pair in expected)
        {
            Transform[] found = FindByName(staticMeshes, pair.Key);
            Assert.AreEqual(pair.Value, found.Length,
                "StaticMeshes.prefab must have " + pair.Value + " actor(s) of " + pair.Key);
            for (int i = 0; i < found.Length; i++)
            {
                GameObject go = found[i].gameObject;
                Assert.IsTrue(go.activeSelf, pair.Key + " actor is inactive");
                Assert.AreEqual(7, go.layer, pair.Key + " must be on StaticMesh layer 7");

                MeshFilter mf = go.GetComponent<MeshFilter>();
                Assert.IsNotNull(mf, pair.Key + " has no MeshFilter");
                Assert.IsNotNull(mf.sharedMesh, pair.Key + " MeshFilter has no mesh");

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr, pair.Key + " has no MeshRenderer");
                Assert.IsTrue(mr.enabled, pair.Key + " MeshRenderer is disabled");
                Material[] mats = mr.sharedMaterials;
                Assert.IsTrue(mats != null && mats.Length > 0, pair.Key + " has no materials");
                for (int m = 0; m < mats.Length; m++)
                    Assert.IsNotNull(mats[m], pair.Key + " material slot " + m + " is null");

                MeshCollider mc = go.GetComponent<MeshCollider>();
                Assert.IsNotNull(mc, pair.Key + " has no MeshCollider");
                Assert.IsTrue(mc.enabled, pair.Key + " MeshCollider is disabled");
                Assert.IsNotNull(mc.sharedMesh, pair.Key + " MeshCollider has no mesh");
                Assert.AreEqual(mf.sharedMesh.name, mc.sharedMesh.name,
                    pair.Key + " collider and renderer must use the same mesh");
            }
        }

        // ---- 2. BSP foundation ramp (Brush13/16/5): opaque, two-sided ----
        GameObject brushesPrefab = LoadPrefab(Tile2018Dir + "/Brushes.prefab");
        MeshRenderer bspRenderer = brushesPrefab.GetComponentInChildren<MeshRenderer>(true);
        Assert.IsNotNull(bspRenderer, "Brushes.prefab has no MeshRenderer");
        Assert.AreEqual(8, bspRenderer.gameObject.layer, "BSP must stay on Brush layer 8");
        Material[] bspMats = bspRenderer.sharedMaterials;
        Assert.IsNotNull(bspMats, "Brushes.prefab has no materials");

        // Resolve submeshes by material name suffix (material assets keep
        // the UE2 texture short name), never by fixed slot index.
        var stairMaterials = new Dictionary<string, int>();
        for (int i = 0; i < bspMats.Length; i++)
        {
            Assert.IsNotNull(bspMats[i], "BSP material slot " + i + " is null");
            string n = bspMats[i].name;
            foreach (string want in new[] { "oren_sylen_001_1", "oren_sylen_in016", "oren_sylen_ai_004" })
                if (n.StartsWith(want, StringComparison.Ordinal))
                    stairMaterials[want] = i;
        }
        foreach (string want in new[] { "oren_sylen_001_1", "oren_sylen_in016", "oren_sylen_ai_004" })
            Assert.IsTrue(stairMaterials.ContainsKey(want),
                "Brushes.prefab has no submesh material for " + want + " (foundation ramp)");

        foreach (var pair in stairMaterials)
        {
            Material mat = bspMats[pair.Value];
            AssertBspMaterialIsOpaque(mat, pair.Key);
            Assert.AreEqual(2f, mat.GetFloat("_Cull"),
                pair.Key + " must stay back-face culled (geometry is emitted two-sided)");
            Assert.IsNotNull(mat.GetTexture("_BaseMap"), pair.Key + " has no _BaseMap texture");
        }

        Mesh bspMesh = bspRenderer.GetComponent<MeshFilter>()?.sharedMesh;
        Assert.IsNotNull(bspMesh, "Brushes.prefab has no mesh");
        Assert.GreaterOrEqual(bspMesh.subMeshCount, 17,
            "Model500 bake must carry all 17 materials, got " + bspMesh.subMeshCount);
        Assert.AreEqual(bspMats.Length, bspMesh.subMeshCount,
            "renderer material slots must match mesh submeshes");

        // Foundation triangles under the cave exit (Unity coords of the
        // compiled Brush13/16/5 footprint). Broad exit volume, per material.
        Vector3[] verts = bspMesh.vertices;
        foreach (var pair in stairMaterials)
        {
            int sub = pair.Value;
            int[] tris = bspMesh.GetTriangles(sub);
            int count = 0;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f;
                // UE exit footprint X 26501..27777, Y 10860..11204, Z -4262..-3752
                // -> Unity X=Y/52.5 206.9..213.4, Y=Z/52.5 -81.2..-71.5,
                // Z=X/52.5 504.8..529.0. Widen generously; the static-mesh
                // flight above is asserted separately, this only proves the
                // BSP ramp triangles exist under it.
                bool inExit = c.x >= 200f && c.x <= 220f && c.y >= -85f && c.y <= -65f
                    && c.z >= 495f && c.z <= 535f;
                if (inExit) count++;
            }
            Assert.Greater(count, 0,
                "no BSP foundation triangles for " + pair.Key + " under the cave exit");
        }

        // ---- 3. New/absent materials from Model500 resolve opaque ----
        // oren_sylen_in008 / in022 only became .mat assets for this bake;
        // a null slot or transparent surface would silently lose temple walls.
        foreach (string want in new[] { "oren_sylen_in008", "oren_sylen_in022", "DE_V_floor01", "DE_V_floor02" })
        {
            bool found = false;
            for (int i = 0; i < bspMats.Length; i++)
            {
                if (bspMats[i].name.StartsWith(want, StringComparison.Ordinal))
                {
                    found = true;
                    AssertBspMaterialIsOpaque(bspMats[i], want);
                    Assert.IsNotNull(bspMats[i].GetTexture("_BaseMap"), want + " has no _BaseMap");
                }
            }
            Assert.IsTrue(found, "Brushes.prefab missing BSP material " + want);
        }
    }

    // ---- #2202 Dark Elf spawn hall & west exit clearance invariants ---------

    [Test]
    public void Spawn_hall_has_no_dividing_wall_in_dump_or_baked_mesh()
    {
        // #2202 regression: raw pre-CSG bakes left additive brush walls
        // dividing the Shilen Temple hall around DE spawn (28295, 11063, -4224).
        // Verify unobstructed line-of-sight from spawn at player chest height
        // (Z=-4150) to all four hall boundaries in both 20_18.t3d and the baked
        // Brushes_Mesh.asset.
        var spawn = new Vector3(28295f, 11063f, -4150f);
        var hallSegments = new[]
        {
            new KeyValuePair<string, Vector3>("+X east to statue wall", new Vector3(30400f, 11063f, -4150f)),
            new KeyValuePair<string, Vector3>("-X west to exit stairs", new Vector3(27600f, 11063f, -4150f)),
            new KeyValuePair<string, Vector3>("-Y north hall wall", new Vector3(28295f, 10320f, -4150f)),
            new KeyValuePair<string, Vector3>("+Y south hall wall", new Vector3(28295f, 11740f, -4150f)),
        };

        var brushes = Load2018();
        foreach (var seg in hallSegments)
        {
            string dumpHit = FindFirstDumpSegmentHit(brushes, spawn, seg.Value);
            Assert.IsNull(dumpHit,
                "20_18.t3d has a wall dividing the DE spawn hall (" + seg.Key + "): " + dumpHit);
        }

        Mesh bspMesh = LoadBaked2018BspMesh();
        foreach (var seg in hallSegments)
        {
            string meshHit = FindFirstBakedMeshSegmentHit(bspMesh, UeToUnity(spawn), UeToUnity(seg.Value));
            Assert.IsNull(meshHit,
                "baked Brushes_Mesh has a wall dividing the DE spawn hall (" + seg.Key + "): " + meshHit);
        }
    }

    [Test]
    public void Spawn_west_exit_doorway_is_unobstructed_and_portal_faces_excluded()
    {
        // #2202 regression: the west temple exit doorway (X=26328,
        // Y=10776..11288, Z=-3778..-3248) must not be sealed by BSP geometry
        // or leftover PF_Invisible / PF_Portal / ZonePortal sheet faces.
        var brushes = Load2018();
        foreach (var b in brushes)
        {
            if (b.name == "Brush279" || b.name == "Brush281") continue;
            foreach (var p in b.polygons)
            {
                if (L2BspPolyFlags.Contains(p.polyFlags, "PF_Invisible")
                    || L2BspPolyFlags.Contains(p.polyFlags, "PF_Portal")
                    || L2BspPolyFlags.IsPortalCapTexture(p.texture))
                {
                    Assert.IsFalse(L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture),
                        b.name + " portal/invisible polygon must be excluded from world mesh: " + p.texture);
                    continue;
                }

                Assert.IsTrue(L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture),
                    b.name + " carries unexpected non-renderable polygon: " + p.texture);
                Assert.IsTrue(L2BspPolyFlags.IsBrushTextureRenderable(p.texture),
                    b.name + " carries non-renderable texture in compiled world dump: " + p.texture);
            }
        }

        Mesh bspMesh = LoadBaked2018BspMesh();
        float[] ys = { 10880f, 11032f, 11180f };
        float[] zs = { -3700f, -3550f };
        for (int yi = 0; yi < ys.Length; yi++)
        {
            for (int zi = 0; zi < zs.Length; zi++)
            {
                var inside = new Vector3(26500f, ys[yi], zs[zi]);
                var outside = new Vector3(25000f, ys[yi], zs[zi]);
                string label = "Y=" + ys[yi] + ", Z=" + zs[zi];

                string dumpHit = FindFirstDumpSegmentHit(brushes, inside, outside);
                Assert.IsNull(dumpHit,
                    "20_18.t3d blocks DE temple west exit (" + label + "): " + dumpHit);

                string meshHit = FindFirstBakedMeshSegmentHit(bspMesh, UeToUnity(inside), UeToUnity(outside));
                Assert.IsNull(meshHit,
                    "baked Brushes_Mesh blocks DE temple west exit (" + label + "): " + meshHit);
            }
        }
    }

    static Vector3 UeToUnity(Vector3 ue)
    {
        float uuToUnity = L2WorldUnits.UuToUnity;
        return new Vector3(ue.y * uuToUnity, ue.z * uuToUnity, ue.x * uuToUnity);
    }

    static Mesh LoadBaked2018BspMesh()
    {
        GameObject brushesPrefab = LoadPrefab(Tile2018Dir + "/Brushes.prefab");
        MeshFilter mf = brushesPrefab.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf, "Brushes.prefab has no MeshFilter");
        Assert.IsNotNull(mf.sharedMesh, "Brushes.prefab has no sharedMesh");
        return mf.sharedMesh;
    }

    static string FindFirstDumpSegmentHit(List<L2BspBrush> brushes, Vector3 start, Vector3 end)
    {
        Vector3 dir = end - start;
        float segLen = dir.magnitude;
        if (segLen <= 1e-4f) return null;
        Vector3 rayDir = dir / segLen;

        foreach (var b in brushes)
        {
            if (b.name == "Brush279" || b.name == "Brush281") continue;
            foreach (var p in b.polygons)
            {
                if (!L2BspPolyFlags.ShouldRenderPolygon(p.polyFlags, p.texture)) continue;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(p.texture)) continue;
                Vector3[] w = WorldVerts(b, p);
                if (w.Length < 3) continue;
                for (int i = 1; i + 1 < w.Length; i++)
                {
                    if (SegmentIntersectsTriangle(start, rayDir, segLen, w[0], w[i], w[i + 1], out float t))
                    {
                        Vector3 hit = start + rayDir * t;
                        return b.name + " (" + p.texture + ") at UE " + hit;
                    }
                }
            }
        }
        return null;
    }

    static string FindFirstBakedMeshSegmentHit(Mesh mesh, Vector3 start, Vector3 end)
    {
        Vector3 dir = end - start;
        float segLen = dir.magnitude;
        if (segLen <= 1e-4f) return null;
        Vector3 rayDir = dir / segLen;

        Vector3[] verts = mesh.vertices;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] tris = mesh.GetTriangles(sub);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                if (SegmentIntersectsTriangle(start, rayDir, segLen,
                    verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], out float t))
                {
                    Vector3 hit = start + rayDir * t;
                    return "submesh[" + sub + "] at Unity " + hit;
                }
            }
        }
        return null;
    }

    static bool SegmentIntersectsTriangle(
        Vector3 origin, Vector3 dir, float maxDist,
        Vector3 v0, Vector3 v1, Vector3 v2, out float t)
    {
        t = 0f;
        const float eps = 1e-6f;
        Vector3 e1 = v1 - v0;
        Vector3 e2 = v2 - v0;
        Vector3 h = Vector3.Cross(dir, e2);
        float a = Vector3.Dot(e1, h);
        if (a > -eps && a < eps) return false;

        float f = 1f / a;
        Vector3 s = origin - v0;
        float u = f * Vector3.Dot(s, h);
        if (u < -eps || u > 1f + eps) return false;

        Vector3 q = Vector3.Cross(s, e1);
        float v = f * Vector3.Dot(dir, q);
        if (v < -eps || u + v > 1f + eps) return false;

        float hitT = f * Vector3.Dot(e2, q);
        if (hitT <= eps || hitT >= maxDist - eps) return false;
        t = hitT;
        return true;
    }

    const string StaticMeshModulate2XShader = "L2/World/StaticMeshModulate2X";

    static void AssertBspMaterialIsOpaque(Material mat, string label)
    {
        Assert.IsNotNull(mat);
        Assert.IsNotNull(mat.shader, label + " has no shader");
        if (mat.shader.name == StaticMeshModulate2XShader)
        {
            Assert.IsTrue(mat.HasProperty("_SrcBlend") && mat.HasProperty("_DstBlend"),
                label + " missing blend properties on " + StaticMeshModulate2XShader);
            Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"),
                label + " must be opaque (SrcBlend One)");
            Assert.AreEqual((float)BlendMode.Zero, mat.GetFloat("_DstBlend"),
                label + " must be opaque (DstBlend Zero)");
            return;
        }

        Assert.IsTrue(mat.HasProperty("_Surface"), label + " missing _Surface on URP Lit");
        Assert.AreEqual(0f, mat.GetFloat("_Surface"), label + " must be opaque (_Surface 0)");
    }

    static L2BspPoly Quad(string texture, params Vector3[] verts)
    {
        return new L2BspPoly
        {
            texture = texture,
            polyFlags = new[] { "PF_Default" },
            origin = Vector3.zero,
            textureU = Vector3.right * 128f,
            textureV = Vector3.forward * 128f,
            normal = Vector3.Cross(verts[1] - verts[0], verts[2] - verts[0]).normalized,
            vertices = verts
        };
    }

    static L2BspBrush BoxBrush(string name, string oper, float px, float py, float pz, Vector3 lo, Vector3 hi)
    {
        Vector3 C(float x, float y, float z) => new Vector3(x, y, z);
        float x0 = lo.x, y0 = lo.y, z0 = lo.z, x1 = hi.x, y1 = hi.y, z1 = hi.z;
        return new L2BspBrush
        {
            name = name,
            csgOper = oper,
            position = new Vector3(px, py, pz),
            prePivot = Vector3.zero,
            polyFlags = new[] { "PF_Default" },
            polygons = new[]
            {
                Quad("T.A", C(x0,y0,z0), C(x1,y0,z0), C(x1,y0,z1), C(x0,y0,z1)),
                Quad("T.A", C(x0,y1,z0), C(x1,y1,z0), C(x1,y1,z1), C(x0,y1,z1)),
                Quad("T.A", C(x0,y0,z0), C(x0,y1,z0), C(x0,y1,z1), C(x0,y0,z1)),
                Quad("T.A", C(x1,y0,z0), C(x1,y1,z0), C(x1,y1,z1), C(x1,y0,z1)),
                Quad("T.A", C(x0,y0,z1), C(x1,y0,z1), C(x1,y1,z1), C(x0,y1,z1)),
                Quad("T.A", C(x0,y0,z0), C(x1,y0,z0), C(x1,y1,z0), C(x0,y1,z0))
            }
        };
    }
}
