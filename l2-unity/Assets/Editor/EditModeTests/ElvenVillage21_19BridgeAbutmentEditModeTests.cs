using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3119 — Elven Village <c>21_19</c> main bridge: BSP walk deck, terrain sheet, and abutment
/// fill must meet at the retail bridge legs/gates without an open seam (underside air gap or missed
/// lateral approach hit). Deck Y is compared to heightmap/mesh sampling via
/// <see cref="MapTileShippedTerrainSheetSampling"/>; BSP closure uses <see cref="L2BspTerrainAbutmentSeamAudit"/>.
/// </summary>
public sealed class ElvenVillage21_19BridgeAbutmentEditModeTests
{
    const string TileId = "21_19";
    const string TileFolder = "Assets/Resources/Data/Maps/21_19";
    const string BrushesPrefabPath = TileFolder + "/Brushes.prefab";
    const string TerrainPrefabPath = TileFolder + "/" + TileId + ".prefab";
    const string StaticMeshesPath = TileFolder + "/StaticMeshes.prefab";
    const string LegMeshName = "Oren_HEV_S.O_E_Brg_LEG";
    static readonly string[] AbutmentFillMeshTokens = { "O_E_Brg_LEG", "O_E_Brg_Gate_bottom", "O_E_Brg_Gate" };

    const float DeckDiskRadiusM = 8f;
    const float AbutmentStaticGatherRadiusM = 18f;
    const float DeckZToleranceM = 0.25f;
    const float LegVerticalFillMinM = 2.5f;

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string DataRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    static string PlacementT3dPath()
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, TileId);
        return L2MetaDumpResolver.RequireT3dPath(placementDump);
    }

    [Test]
    public void Shipped_brush_bake_matches_winding_emitter_stamp()
    {
        string t3d = PlacementT3dPath();
        Assert.IsTrue(File.Exists(t3d), t3d);
        var brushes = L2T3DBrushParser.ParseFile(t3d);
        string stale = L2BspBrushBakeStamp.StaleReason(TileFolder, brushes, ProjectRoot);
        Assert.IsNull(stale, TileId + " Brushes_Mesh bake stamp: " + stale);
    }

    [Test]
    public void Baked_brushes_submesh_materials_for_oren_hev_are_cull_off()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPrefabPath);
        Assert.IsNotNull(prefab);
        var renderer = prefab.GetComponentInChildren<MeshRenderer>(true);
        Assert.IsNotNull(renderer);
        Material[] mats = renderer.sharedMaterials;
        int checkedCount = 0;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat == null)
                continue;
            string path = AssetDatabase.GetAssetPath(mat) ?? string.Empty;
            if (path.IndexOf("oren_hev", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            checkedCount++;
            Assert.IsTrue(mat.HasProperty("_Cull"), mat.name + " missing _Cull");
            Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f, path);
        }

        Assert.Greater(checkedCount, 0, "expected at least one oren_hev BSP submesh material on Brushes.prefab");
    }

    [Test]
    public void Face_audit_reports_no_culled_two_sided_oren_hev_on_21_19()
    {
        List<L2TileFaceAudit.Record> audit = L2TileFaceAudit.AuditTile(DataRoot, TileId);
        var culled = new List<L2TileFaceAudit.Record>();
        for (int i = 0; i < audit.Count; i++)
        {
            L2TileFaceAudit.Record r = audit[i];
            if (r.kind == "culled-two-sided" && r.subject != null
                && r.subject.IndexOf("oren_hev", System.StringComparison.OrdinalIgnoreCase) >= 0)
                culled.Add(r);
        }

        Assert.AreEqual(0, culled.Count,
            TileId + " oren_hev materials must not stay backface-culled on BSP/static meshes: "
            + string.Join(", ", culled.ConvertAll(c => c.subject)));
    }

    [Test]
    public void Terrain_heightmap_matches_shipped_sheet_at_bridge_abutment_probes()
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(TileId);
        TerrainHeightmapSamples heights = TerrainHeightmapSamples.ReadBmp(meta.terrainMapPath, TileId);
        var terrainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TerrainPrefabPath);
        Assert.IsNotNull(terrainPrefab);
        var mf = terrainPrefab.GetComponent<MeshFilter>();
        Assert.IsNotNull(mf?.sharedMesh);

        Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(TileId);
        Vector3 scale = terrainPrefab.transform.localScale;

        foreach (L2BspTerrainAbutmentSeamAudit.Probe probe in L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge)
        {
            Vector3 unity = L2BspTerrainAbutmentSeamAudit.UeToUnity(probe.DeckUe);
            Assert.IsTrue(
                MapTileShippedTerrainSheetSampling.TrySampleHeightmapWorldYUu(
                    heights, meta.location, meta.terrainScale, probe.DeckUe.x, probe.DeckUe.y, out float zUu),
                probe.Name + " heightmap sample");
            float heightmapYm = zUu * VectorUtils.L2UuToUnity;
            float meshYm = MapTileShippedTerrainSheetSampling.SampleMeshWorldY(
                mf.sharedMesh, corner, scale, unity.x, unity.z);
            Assert.LessOrEqual(Mathf.Abs(meshYm - heightmapYm), 0.06f,
                probe.Name + " terrain mesh vs heightmap");
        }
    }

    [Test]
    public void Bsp_walk_deck_height_matches_retail_probe_at_bridge_abutments()
    {
        Mesh brushMesh = LoadBrushesMesh();
        List<Vector3> verts = new List<Vector3>(brushMesh.vertices);

        foreach (L2BspTerrainAbutmentSeamAudit.Probe probe in L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge)
        {
            Vector3 unity = L2BspTerrainAbutmentSeamAudit.UeToUnity(probe.DeckUe);
            float deckY = L2BspTerrainAbutmentSeamAudit.MaxWalkDeckYInDisk(verts, unity, DeckDiskRadiusM);
            Assert.IsTrue(float.IsFinite(deckY), probe.Name + " missing BSP deck vertices");
            Assert.LessOrEqual(Mathf.Abs(deckY - unity.y), DeckZToleranceM,
                probe.Name + " BSP walk deck Y vs retail StaticMeshActor Z");
        }
    }

    [Test]
    public void Bridge_abutments_have_no_open_underside_in_baked_bsp()
    {
        Mesh brushMesh = LoadBrushesMesh();
        var verts = new List<Vector3>(brushMesh.vertices);
        var tris = L2BspTerrainAbutmentSeamAudit.GatherTriangleSets(brushMesh);

        foreach (L2BspTerrainAbutmentSeamAudit.Probe probe in L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge)
        {
            Vector3 deckCenter = L2BspTerrainAbutmentSeamAudit.UeToUnity(probe.DeckUe);
            float deckTopY = L2BspTerrainAbutmentSeamAudit.MaxWalkDeckYInDisk(verts, deckCenter, DeckDiskRadiusM);
            var undersideOrigin = new Vector3(deckCenter.x, deckTopY - 0.02f, deckCenter.z);
            Assert.IsTrue(
                L2BspTerrainAbutmentSeamAudit.TryFirstDownwardHit(
                    verts, tris, undersideOrigin, 3f, out float hitY),
                probe.Name + " downward ray found no BSP fill under deck lip");
            Assert.LessOrEqual(deckTopY - hitY, L2BspTerrainAbutmentSeamAudit.MaxDeckUndersideAirGapM,
                probe.Name + " open underside air gap under deck");
        }
    }

    [Test]
    public void Bridge_abutment_lateral_approach_is_closed_by_bsp_and_static_fill()
    {
        Mesh brushMesh = LoadBrushesMesh();
        var verts = new List<Vector3>(brushMesh.vertices);
        var tris = L2BspTerrainAbutmentSeamAudit.GatherTriangleSets(brushMesh);

        GameObject staticRoot = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(staticRoot, StaticMeshesPath);

        foreach (L2BspTerrainAbutmentSeamAudit.Probe probe in L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge)
        {
            Vector3 deckCenter = L2BspTerrainAbutmentSeamAudit.UeToUnity(probe.DeckUe);
            var combinedVerts = new List<Vector3>(verts);
            var combinedTris = new List<int[]>(tris);
            L2BspTerrainAbutmentSeamAudit.AppendStaticAbutmentFillNearProbe(
                staticRoot,
                deckCenter,
                AbutmentStaticGatherRadiusM,
                AbutmentFillMeshTokens,
                combinedVerts,
                combinedTris);

            Vector3 outward = -probe.InwardApproachUnityDir;
            Vector3 lateralStart = deckCenter + outward * 2.2f + Vector3.up * 0.35f;
            Assert.IsTrue(
                L2BspTerrainAbutmentSeamAudit.TryLateralApproachHit(
                    combinedVerts, combinedTris, lateralStart, probe.InwardApproachUnityDir, 2.5f, out float hitDist),
                probe.Name + " lateral approach ray missed BSP + static abutment fill");
            Assert.LessOrEqual(hitDist, L2BspTerrainAbutmentSeamAudit.MaxLateralApproachMissM,
                probe.Name + " lateral seam gap at abutment");
        }
    }

    [Test]
    public void Brg_leg_static_meshes_span_vertical_fill_at_west_and_east_abutments()
    {
        GameObject staticRoot = AssetDatabase.LoadAssetAtPath<GameObject>(StaticMeshesPath);
        Assert.IsNotNull(staticRoot, StaticMeshesPath);

        AssertLegFillNear(staticRoot, L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge[0]);
        AssertLegFillNear(staticRoot, L2BspTerrainAbutmentSeamAudit.ElvenVillage21_19MainBridge[1]);
    }

    static void AssertLegFillNear(GameObject staticRoot, L2BspTerrainAbutmentSeamAudit.Probe legProbe)
    {
        Vector3 deck = L2BspTerrainAbutmentSeamAudit.UeToUnity(legProbe.DeckUe);
        bool found = false;
        foreach (Transform child in staticRoot.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.IndexOf(LegMeshName, System.StringComparison.Ordinal) < 0)
                continue;
            var mf = child.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                continue;
            Bounds b = TransformBounds(child, mf.sharedMesh.bounds);
            Vector3 horizontal = new Vector3(b.center.x - deck.x, 0f, b.center.z - deck.z);
            if (horizontal.magnitude > 14f)
                continue;
            found = true;
            float verticalSpan = b.max.y - b.min.y;
            Assert.GreaterOrEqual(verticalSpan, LegVerticalFillMinM,
                legProbe.Name + " " + child.name + " LEG mesh vertical span");
        }

        Assert.IsTrue(found, legProbe.Name + " missing O_E_Brg_LEG near abutment");
    }

    static Mesh LoadBrushesMesh()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPrefabPath);
        Assert.IsNotNull(prefab, BrushesPrefabPath);
        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf?.sharedMesh, "Brushes.prefab mesh");
        return mf.sharedMesh;
    }

    static Bounds TransformBounds(Transform t, Bounds local)
    {
        Vector3 c = local.center;
        Vector3 e = local.extents;
        Vector3 w0 = t.TransformPoint(c + new Vector3(-e.x, -e.y, -e.z));
        Vector3 w1 = t.TransformPoint(c + new Vector3(e.x, e.y, e.z));
        var b = new Bounds(w0, Vector3.zero);
        b.Encapsulate(w1);
        b.Encapsulate(t.TransformPoint(c + new Vector3(-e.x, e.y, -e.z)));
        b.Encapsulate(t.TransformPoint(c + new Vector3(e.x, -e.y, e.z)));
        return b;
    }
}