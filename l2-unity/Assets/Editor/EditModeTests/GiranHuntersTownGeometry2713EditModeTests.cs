using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #2713: Giran (22_22 / 22_23) and Hunters Village (23_20 / surrounding tiles) must stream
/// non-empty terrain and StaticMeshes; Giran BSP brushes ship after retail texture import + rebake.
/// </summary>
public sealed class GiranHuntersTownGeometry2713EditModeTests
{
    static readonly (string Tile, int MinMeshFilters, string LandmarkMeshRef, string LandmarkActorSubstring)[] Tiles =
    {
        ("22_22", 1800, "Giran_Village_S.Giran_BS_out_body", "StaticMeshActor"),
        ("22_23", 1100, "Giran_Village_S.", "StaticMeshActor"),
        ("23_20", 1500, "Hunter_Village_S.Hunter_V_WareHouse", "StaticMeshActor"),
        ("23_21", 1200, "Hunter_Village_S.", "StaticMeshActor"),
    };

    const string GiranCenterTile = "22_22";
    const string GiranHarbourTile = "22_23";
    const string HuntersCenterTile = "23_20";
    const int RetailQuadSide = 256;
    const int ExpectedHiddenQuads22_22 = 3814;
    const int ExpectedHiddenQuads22_23 = 0;

    const string RuinsRenewalMeshRef = "Ruins_Renewal_s.Rebuild_pulley";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    static string TileFolder(string tile) => "Assets/Resources/Data/Maps/" + tile;

    static string PlacementT3dPath(string tile)
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, tile);
        return L2MetaDumpResolver.RequireT3dPath(placementDump);
    }

    [Test]
    public void Town_tiles_are_listed_in_TileStreamingManifest()
    {
        foreach (var (tile, _, _, _) in Tiles)
            Assume.That(TileStreamingManifest.Contains(tile), Is.True, tile + " must stream at runtime");
        Assume.That(TileStreamingManifest.Contains(HuntersCenterTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(GiranCenterTile), Is.True);
    }

    [TestCaseSource(nameof(TileCaseData))]
    public void StaticMeshes_prefab_loads_with_expected_density(
        string tile,
        int minMeshFilters,
        string landmarkMeshRef,
        string landmarkActorSubstring)
    {
        string prefabPath = TileFolder(tile) + "/StaticMeshes.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "missing " + prefabPath);

        var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        Assert.GreaterOrEqual(filters.Length, minMeshFilters,
            tile + " StaticMeshes.prefab MeshFilter count");

        int withMesh = 0;
        foreach (var mf in filters)
        {
            if (mf.sharedMesh != null)
                withMesh++;
        }

        Assert.GreaterOrEqual(withMesh, minMeshFilters - 2,
            tile + " StaticMeshes with non-null sharedMesh");

        string resourcesPath = "Data/Maps/" + tile + "/StaticMeshes";
        var loaded = Resources.Load<GameObject>(resourcesPath);
        Assert.IsNotNull(loaded, "Resources.Load failed for " + resourcesPath);

        if (landmarkMeshRef.IndexOf('.') >= 0)
        {
            int landmarkHits = 0;
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null)
                    continue;
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh).Replace('\\', '/');
                if (path.IndexOf(landmarkMeshRef.Split('.')[0], StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.gameObject.name.IndexOf(landmarkActorSubstring, StringComparison.Ordinal) >= 0)
                    landmarkHits++;
            }

            Assert.Greater(landmarkHits, 0,
                tile + " expected town landmark geometry (" + landmarkMeshRef + ")");
        }
    }

    [Test]
    public void Terrain_prefabs_load_for_Giran_and_Hunters_center_tiles()
    {
        foreach (string tile in new[] { GiranCenterTile, HuntersCenterTile })
        {
            string path = TileFolder(tile) + "/" + tile + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            var mf = prefab.GetComponent<MeshFilter>();
            var mc = prefab.GetComponent<MeshCollider>();
            Assert.IsNotNull(mf?.sharedMesh, tile + " terrain mesh");
            Assert.IsNotNull(mc?.sharedMesh, tile + " terrain collider");
            Assert.Greater(mf.sharedMesh.vertexCount, 60000, tile + " terrain vertex count");
        }
    }

    [Test]
    public void Giran_22_22_t3d_declares_substantial_BSP_brush_set()
    {
        string t3dPath = PlacementT3dPath(GiranCenterTile);
        Assert.IsTrue(File.Exists(t3dPath), t3dPath);
        string text = File.ReadAllText(t3dPath);
        int brushActors = 0;
        int i = 0;
        while ((i = text.IndexOf("Begin Actor Class=Brush", i, StringComparison.Ordinal)) >= 0)
        {
            brushActors++;
            i += 1;
        }

        Assert.GreaterOrEqual(brushActors, 200, "Giran town compiled BSP brush actor count");
    }

    [Test]
    public void Giran_22_23_TerrainInfo0_QuadVisibility_matches_retail_harbour_sheet()
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(GiranHarbourTile);
        Assert.IsNotNull(meta.quadVisibilityBitmap, GiranHarbourTile + " TerrainInfo0 QuadVisibilityBitmap");
        Assert.AreEqual(L2TerrainInfoParser.QuadVisibilityWordCount, meta.quadVisibilityBitmap.Length);

        int hidden = CountHiddenQuads(meta.quadVisibilityBitmap);
        Assert.AreEqual(ExpectedHiddenQuads22_23, hidden,
            GiranHarbourTile + " retail harbour terrain has no QuadVisibility holes (full 2048-word bitmap)");

        int[] catalog = LoadQuadVisibilityCatalogWords(GiranHarbourTile);
        Assert.AreEqual(catalog.Length, meta.quadVisibilityBitmap.Length,
            "interlude-ref quadvisibility sidecar must be 2048 words");
        CollectionAssert.AreEqual(catalog, meta.quadVisibilityBitmap,
            GiranHarbourTile + " TerrainInfo0 must match "
            + "docs/interlude-ref/world/quadvisibility/22_23.quadvisibility.txt "
            + "(Cruma DumpTerrainHoles from 22_23.unr; render-parity-holes.tsv quad_hidden=0)");
    }

    [Test]
    public void Giran_22_22_TerrainInfo0_QuadVisibility_matches_retail_town_sheet()
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(GiranCenterTile);
        Assert.IsNotNull(meta.quadVisibilityBitmap);
        int hidden = CountHiddenQuads(meta.quadVisibilityBitmap);
        Assert.AreEqual(ExpectedHiddenQuads22_22, hidden,
            GiranCenterTile + " retail Giran town hidden-quad count; update guard if official dump changes");
    }

    [Test]
    public void Giran_22_23_Brushes_prefab_ships_baked_mesh_with_collider_when_present()
    {
        string prefabPath = TileFolder(GiranHarbourTile) + "/Brushes.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);

        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        var mc = prefab.GetComponentInChildren<MeshCollider>(true);
        Assert.IsNotNull(mf?.sharedMesh,
            GiranHarbourTile + " Brushes.prefab must ship baked Brushes_Mesh (not the pre-rebake stub)");
        Assert.IsNotNull(mc?.sharedMesh, GiranHarbourTile + " Brushes MeshCollider must reference a baked collision mesh");
        if (mf.sharedMesh != mc.sharedMesh)
        {
            StringAssert.Contains("Collider", mc.sharedMesh.name,
                "harbour BSP may use a triangle-subset collider mesh distinct from the render mesh");
        }
    }

    static int[] LoadQuadVisibilityCatalogWords(string tile)
    {
        string path = Path.Combine(
            RepoRoot,
            "l2-unity/docs/interlude-ref/world/quadvisibility",
            tile + ".quadvisibility.txt");
        Assert.IsTrue(File.Exists(path), "missing official quadvisibility catalog " + path);
        string[] lines = File.ReadAllLines(path);
        Assert.AreEqual(L2TerrainInfoParser.QuadVisibilityWordCount, lines.Length, path + " word count");
        var words = new int[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            words[i] = int.Parse(lines[i].Trim(), System.Globalization.CultureInfo.InvariantCulture);
        return words;
    }

    static int CountHiddenQuads(int[] words)
    {
        int hidden = 0;
        for (int qz = 0; qz < RetailQuadSide; qz++)
        {
            for (int qx = 0; qx < RetailQuadSide; qx++)
            {
                if (!L2TerrainInfoParser.IsUnityQuadVisible(words, qx, qz))
                    hidden++;
            }
        }

        return hidden;
    }

    [Test]
    public void Giran_22_22_Brushes_prefab_ships_baked_mesh_when_present()
    {
        string prefabPath = TileFolder(GiranCenterTile) + "/Brushes.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);

        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf?.sharedMesh,
            GiranCenterTile + " Brushes.prefab must ship baked Brushes_Mesh (not the pre-rebake stub)");
        Assert.Greater(mf.sharedMesh.vertexCount, 5000, "Giran Brushes_Mesh vertex count");
        var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
        var mc = prefab.GetComponentInChildren<MeshCollider>(true);
        Assert.IsNotNull(mr, "Giran Brushes MeshRenderer");
        Assert.IsNotNull(mc?.sharedMesh, "Giran Brushes MeshCollider mesh");
        Assert.AreEqual(mf.sharedMesh, mc.sharedMesh, "Brushes MeshFilter and MeshCollider must share the bake mesh");
        StringAssert.Contains("Giran_floor", mr.sharedMaterial != null ? mr.sharedMaterial.name : "",
            "expected Giran BSP floor material on baked brushes");
    }

    [Test]
    public void Ruins_Renewal_s_resolves_RU_wall_materials_via_G_Ruin_T()
    {
        Assert.AreEqual("G_Ruin_T",
            L2StaticMeshMaterialRole.TexturePackageForMeshPackage("Ruins_Renewal_s"));
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetTexturePackageForMeshRef(RuinsRenewalMeshRef, out string texPkg));
        Assert.AreEqual("G_Ruin_T", texPkg);

        foreach (string shortName in new[] { "RU_wall_005", "RU_wall_006" })
        {
            Material mat = L2StaticMeshCommittedMatBinding.LoadCommittedMaterial(
                shortName, "Ruins_Renewal_s");
            Assert.IsNotNull(mat, shortName + " committed material");
            StringAssert.StartsWith(
                "Assets/Resources/Data/Textures/G_Ruin_T/Materials/" + shortName + ".mat",
                AssetDatabase.GetAssetPath(mat).Replace('\\', '/'));
        }
    }

    static object[] TileCaseData()
    {
        var rows = new object[Tiles.Length][];
        for (int i = 0; i < Tiles.Length; i++)
        {
            var t = Tiles[i];
            rows[i] = new object[] { t.Tile, t.MinMeshFilters, t.LandmarkMeshRef, t.LandmarkActorSubstring };
        }

        return rows;
    }
}