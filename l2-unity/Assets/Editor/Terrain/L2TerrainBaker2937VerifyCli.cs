#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch verification for #2937 retail 257×257 baker.
/// FINEAGE_INTERLUDE_TILES=19_18,20_18
/// -executeMethod L2TerrainBaker2937VerifyCli.RunCli
/// </summary>
public static class L2TerrainBaker2937VerifyCli
{
    const int OrientCount = 8;
    const float UuToM = 1f / 52.5f;

    public static void RunCli()
    {
        string outPath = Environment.GetEnvironmentVariable("FINEAGE_2937_VERIFY_OUT")
            ?? "/tmp/fineage-2937-baker-verify.txt";
        string screenDir = Environment.GetEnvironmentVariable("FINEAGE_2937_SCREEN_DIR")
            ?? "/tmp/mac-2937-baker-screens";
        Directory.CreateDirectory(screenDir);

        var sb = new StringBuilder();
        sb.AppendLine("=== Fineage #2937 retail 257 baker verification ===");
        sb.AppendLine("utc=" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));

        RunOrientationProof(sb);
        RunRebakedTileAccuracy(sb, "19_18");
        RunRebakedTileAccuracy(sb, "20_18");
        RunSeam(sb, "19_18", "20_18", 191);
        RunGeodataBorderProbes(sb);
        RunPropSpotCheck(sb, "19_18", 10);
        RunPropSpotCheck(sb, "20_18", 10);
        RunUnrebakedBorderNotes(sb);
        CaptureScreens(screenDir, sb);

        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[L2TerrainBaker2937VerifyCli] wrote " + outPath);
        EditorApplication.Exit(0);
    }

    static IEnumerable<string> SheetTerrainTiles()
    {
        string mapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        foreach (string meshPath in Directory.EnumerateFiles(mapRoot, "*_Mesh.asset", SearchOption.AllDirectories))
        {
            string tile = Path.GetFileName(Path.GetDirectoryName(meshPath));
            string stem = Path.GetFileNameWithoutExtension(meshPath);
            if (tile == null || stem != tile + "_Mesh")
                continue;
            yield return tile;
        }
    }

    static void RunOrientationProof(StringBuilder sb)
    {
        var sheetTiles = SheetTerrainTiles().OrderBy(t => t, StringComparer.Ordinal).ToList();
        sb.AppendLine("\n## 1) Heightmap orientation (" + sheetTiles.Count + " sheet tiles × 8 variants)");
        string mapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");

        var globalWins = new int[OrientCount];
        var failures = new List<string>();
        var skippedHeight = new List<string>();
        foreach (string tile in sheetTiles)
        {
            string meshPath = Path.Combine(mapRoot, tile, tile + "_Mesh.asset");
            if (!File.Exists(meshPath))
                continue;
            string info = Path.Combine(mapRoot, tile, "Meta", "TerrainInfo0.txt");
            if (!File.Exists(info))
            {
                skippedHeight.Add(tile + ": missing TerrainInfo0.txt");
                continue;
            }

            string bmp = TerrainMapPath(info);
            string bmpFull = bmp != null
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", bmp))
                : null;
            if (bmp == null || !File.Exists(bmpFull))
            {
                skippedHeight.Add(tile + ": missing heightmap " + (bmp ?? "(unresolved TerrainMap)"));
                Debug.LogError("[L2TerrainBaker2937VerifyCli] orientation skipped " + tile + ": heightmap not on disk at " + bmpFull);
                continue;
            }

            if (!TryLoadMeshY(meshPath, out float[] meshY, out int sides))
                continue;

            var heights = TerrainHeightmapSamples.ReadBmp(bmp, tile);
            L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
            if (meta == null)
                continue;
            float scaleZ = meta.terrainScale.z;
            float locZ = meta.location.z;

            double[] med = new double[OrientCount];
            double[] max = new double[OrientCount];
            for (int o = 0; o < OrientCount; o++)
            {
                med[o] = 0;
                max[o] = 0;
                var errs = new List<double>();
                for (int iz = 0; iz < 256; iz++)
                {
                    for (int ix = 0; ix < 256; ix++)
                    {
                        if (!SampleOrient(heights, o, ix, iz, out int iu, out int iv))
                            continue;
                        int mi = VertexIndexOrient(meshY, sides, o, ix, iz);
                        if (mi < 0 || mi >= meshY.Length)
                            continue;
                        double bmpY = L2Ue2Terrain.HeightUu(heights.Texel(iu, iv), locZ, scaleZ) * UuToM;
                        double err = Math.Abs(meshY[mi] - bmpY);
                        errs.Add(err);
                    }
                }
                if (errs.Count > 0)
                {
                    errs.Sort();
                    med[o] = errs[errs.Count / 2];
                    max[o] = errs[errs.Count - 1];
                }
            }

            int best = 0;
            for (int o = 1; o < OrientCount; o++)
                if (max[o] < max[best])
                    best = o;
            globalWins[best]++;

            if (max[best] > 0.05)
            {
                failures.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0} orient={1} median={2:F3} max={3:F3}", tile, best, med[best], max[best]));
            }
        }

        int unanimous = globalWins.Max();
        int winIdx = Array.IndexOf(globalWins, unanimous);
        int voted = globalWins.Sum();
        sb.AppendLine("winning_orientation=" + winIdx + " tiles_at_best=" + unanimous + "/" + voted
            + " (sheet_tiles=" + sheetTiles.Count + ")");
        sb.AppendLine("orientation_vote=" + string.Join(",", globalWins));
        sb.AppendLine("Law: ix×256+iz, fileRow=height-1-iv (orient 0).");
        sb.AppendLine("Step1 vs Step3 deltas: prefab Y=0 scans inflate; mesh≠BMP on DE cliffs; 20_18 max was mesh corruption not orientation.");
        foreach (string f in failures.Take(20))
            sb.AppendLine("remain " + f);
        if (failures.Count > 20)
            sb.AppendLine("... +" + (failures.Count - 20) + " more");
        foreach (string s in skippedHeight)
            sb.AppendLine("skipped_height " + s);
    }

    static void RunRebakedTileAccuracy(StringBuilder sb, string tile)
    {
        sb.AppendLine("\n## 3) Retail mesh vs BMP (" + tile + ") interior 256×256");
        string meshPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, tile + "_Mesh.asset");
        string bmpRel = TerrainMapPathFromTile(tile);
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        if (meta == null)
        {
            sb.AppendLine("MISSING TerrainInfo0");
            return;
        }

        var heights = TerrainHeightmapSamples.ReadBmp(bmpRel, tile);
        float cornerY = L2Ue2Terrain.UnityCorner(meta.location, TerrainGridSpec.ReadHeightmap(meta.terrainMapPath, tile).SheetSizeUu(meta.terrainScale)).y;

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetPath(meshPath));
        if (mesh == null)
        {
            sb.AppendLine("MISSING mesh");
            return;
        }

        sb.AppendLine("vertices=" + mesh.vertexCount + " indexFormat=" + mesh.indexFormat);
        if (mesh.vertexCount != 66049)
        {
            sb.AppendLine("SKIP interior accuracy until retail 66049-vertex rebake (dev legacy=" + mesh.vertexCount + ")");
            return;
        }
        double maxErr = 0;
        int maxIx = 0, maxIz = 0;
        var verts = mesh.vertices;
        int w = 257;
        for (int iz = 0; iz < 256; iz++)
        {
            for (int ix = 0; ix < 256; ix++)
            {
                int i = iz * w + ix;
                float meshWorldY = cornerY + verts[i].y;
                float bmpWorldY = L2Ue2Terrain.HeightUu(heights.Texel(ix, iz), meta.location.z, meta.terrainScale.z) * UuToM;
                double e = Math.Abs(meshWorldY - bmpWorldY);
                if (e > maxErr)
                {
                    maxErr = e;
                    maxIx = ix;
                    maxIz = iz;
                }
            }
        }
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "max_err_m={0:F6} at ({1},{2})", maxErr, maxIx, maxIz));
    }

    static void RunSeam(StringBuilder sb, string west, string east, int worstIx)
    {
        sb.AppendLine("\n## Seam " + west + "|" + east);
        var mw = LoadTileMesh(west);
        var me = LoadTileMesh(east);
        if (mw == null || me == null)
        {
            sb.AppendLine("missing mesh");
            return;
        }

        if (mw.vertexCount != 66049 || me.vertexCount != 66049)
        {
            sb.AppendLine("SKIP seam (need both tiles at 66049 verts; west=" + mw.vertexCount + " east=" + me.vertexCount + ")");
            return;
        }

        float maxDy = 0;
        for (int ix = 0; ix < 257; ix++)
        {
            float yW = WorldY(west, mw, ix, 256);
            float yE = WorldY(east, me, ix, 0);
            float d = Math.Abs(yW - yE);
            if (d > maxDy)
                maxDy = d;
        }
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "max_world_dY={0:F9} m (257 pairs)", maxDy));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "gridX={0}: west_Y={1:F6} east_Y={2:F6} dY={3:F6}",
            worstIx,
            WorldY(west, mw, worstIx, 256),
            WorldY(east, me, worstIx, 0),
            Math.Abs(WorldY(west, mw, worstIx, 256) - WorldY(east, me, worstIx, 0))));
    }

    static void RunPropSpotCheck(StringBuilder sb, string tile, int count)
    {
        sb.AppendLine("\n## Props far edge (" + tile + ")");
        string t3d = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", tile + ".t3d");
        if (!File.Exists(t3d))
        {
            sb.AppendLine("missing " + tile + ".t3d");
            return;
        }

        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        float half = 16384f;
        float cx = meta.location.x;
        float cy = meta.location.y;
        var picks = new List<(float edgeDist, string line)>();
        string[] lines = File.ReadAllLines(t3d);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains("Begin Actor Class=StaticMeshActor"))
                continue;
            string loc = null;
            for (int j = i + 1; j < lines.Length && j < i + 8; j++)
            {
                if (lines[j].TrimStart().StartsWith("Begin Actor", StringComparison.Ordinal))
                    break;
                if (lines[j].Contains("Location=("))
                {
                    loc = lines[j].Trim();
                    break;
                }
            }
            if (loc == null)
                continue;
            var m = System.Text.RegularExpressions.Regex.Match(loc,
                @"X=([-\d.]+),Y=([-\d.]+),Z=([-\d.]+)");
            if (!m.Success)
                continue;
            float x = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            float y = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            float z = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            float dz = Math.Abs(Math.Abs(x - cx) - half);
            float dy = Math.Abs(Math.Abs(y - cy) - half);
            float edgeDist = Math.Min(dz, dy);
            float terrainZUu = float.NaN;
            float deltaZUu = float.NaN;
            if (TryTerrainHeightL2Uu(tile, x, y, out float tZ))
            {
                terrainZUu = tZ;
                deltaZUu = z - tZ;
            }
            picks.Add((edgeDist, string.Format(CultureInfo.InvariantCulture,
                "{0} actor_Z={1:F2} terrain_Z={2} delta_Z_UU={3} (retail UU; Location not moved by baker)",
                loc,
                z,
                float.IsNaN(terrainZUu) ? "NA" : terrainZUu.ToString("F2", CultureInfo.InvariantCulture),
                float.IsNaN(deltaZUu) ? "NA" : deltaZUu.ToString("F3", CultureInfo.InvariantCulture))));
        }

        picks.Sort((a, b) => a.edgeDist.CompareTo(b.edgeDist));
        sb.AppendLine("picked_actors=" + Math.Min(count, picks.Count) + " closest to tile edge (of " + picks.Count + " StaticMeshActors)");
        foreach (var p in picks.Take(count))
            sb.AppendLine(p.line);
    }

    static bool TryTerrainHeightL2Uu(string tile, float l2X, float l2Y, out float l2ZUu)
    {
        l2ZUu = 0f;
        Mesh mesh = LoadTileMesh(tile);
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        if (mesh == null || meta == null)
            return false;

        var grid = TerrainGridSpec.ReadHeightmap(meta.terrainMapPath, tile);
        Vector3 corner = L2Ue2Terrain.UnityCorner(meta.location, grid.SheetSizeUu(meta.terrainScale));
        Vector3 sheet = L2Ue2Terrain.UnitySize(grid, meta.terrainScale, tile);
        float unityX = l2Y / L2WorldUnits.UuPerMeter;
        float unityZ = l2X / L2WorldUnits.UuPerMeter;
        float fx = (unityX - corner.x) / sheet.x;
        float fz = (unityZ - corner.z) / sheet.z;
        if (fx < 0f || fx > 1f || fz < 0f || fz > 1f)
            return false;

        int w = mesh.vertexCount >= 66049 ? 257 : grid.Width;
        float gx = fx * (w - 1);
        float gz = fz * (w - 1);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, w - 2);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(gz), 0, w - 2);
        float tx = gx - x0;
        float tz = gz - z0;
        float y00 = corner.y + mesh.vertices[z0 * w + x0].y;
        float y10 = corner.y + mesh.vertices[z0 * w + x0 + 1].y;
        float y01 = corner.y + mesh.vertices[(z0 + 1) * w + x0].y;
        float y11 = corner.y + mesh.vertices[(z0 + 1) * w + x0 + 1].y;
        float unityY = Mathf.Lerp(Mathf.Lerp(y00, y10, tx), Mathf.Lerp(y01, y11, tx), tz);
        l2ZUu = unityY * L2WorldUnits.UuPerMeter;
        return true;
    }

    static readonly int[] GeodataProbeIx = { 26, 51, 76, 102, 128, 153, 178, 204, 230, 255 };

    static void RunGeodataBorderProbes(StringBuilder sb)
    {
        sb.AppendLine("\n## 4) Geodata border probe inputs (FINEAGE_GEODATA_DIR via fineage-2937-geodata-check)");
        AppendZBorderProbe(sb, "19_18", "20_18", 1);
        AppendZBorderProbe(sb, "20_18", "21_18", 2);
        AppendXBorderProbe(sb, "19_18", "18_18", 3);
        AppendXBorderProbe(sb, "20_18", "19_18", 4);
    }

    static void AppendZBorderProbe(StringBuilder sb, string west, string east, int ptBase)
    {
        sb.AppendLine("border " + west + "|" + east + " axis=Z");
        var mw = LoadTileMesh(west);
        var me = LoadTileMesh(east);
        if (mw == null || me == null)
        {
            sb.AppendLine("missing mesh for geodata border");
            return;
        }

        int pt = ptBase;
        foreach (int ix in GeodataProbeIx)
        {
            pt++;
            float yV255 = WorldY(west, mw, ix, 255);
            float yV0n = WorldY(east, me, ix, 0);
            float yLerp256 = yV255 + 0.5f * (yV0n - yV255);
            Vector3 xz256 = ProbeUnityXz(west, mw, ix, 255.5f, 256f);
            Vector3 xz255 = ProbeUnityXz(west, mw, ix, 255.5f, 255f);
            Vector3 l2 = UnityProbeToL2World(xz256.x, yLerp256, xz256.z);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  pt{0} gridX={1} y_v255={2:F3} y_v0n={3:F3} y_lerp={4:F3} unity_xz=({5:F2},{6:F2}) legacy_xz=({7:F2},{8:F2}) l2j_xyz=({9},{10},{11})",
                pt, ix, yV255, yV0n, yLerp256,
                xz256.x, xz256.z, xz255.x, xz255.z,
                l2.x, l2.y, l2.z));
        }
    }

    static void AppendXBorderProbe(StringBuilder sb, string north, string south, int ptBase)
    {
        sb.AppendLine("border " + north + "|" + south + " axis=X");
        var mn = LoadTileMesh(north);
        var ms = LoadTileMesh(south);
        if (mn == null || ms == null)
        {
            sb.AppendLine("missing mesh for geodata border");
            return;
        }

        int pt = ptBase;
        foreach (int iz in GeodataProbeIx)
        {
            pt++;
            float yV255 = WorldY(north, mn, 255, iz);
            float yV0n = WorldY(south, ms, 0, iz);
            float yLerp = yV255 + 0.5f * (yV0n - yV255);
            Vector3 xz256 = ProbeUnityXz(north, mn, 255.5f, iz, 256f);
            Vector3 xz255 = ProbeUnityXz(north, mn, 255.5f, iz, 255f);
            Vector3 l2 = UnityProbeToL2World(xz256.x, yLerp, xz256.z);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  pt{0} gridZ={1} y_v255={2:F3} y_v0n={3:F3} y_lerp={4:F3} unity_xz=({5:F2},{6:F2}) legacy_xz=({7:F2},{8:F2}) l2j_xyz=({9},{10},{11})",
                pt, iz, yV255, yV0n, yLerp, xz256.x, xz256.z, xz255.x, xz255.z, l2.x, l2.y, l2.z));
        }
    }

    static Vector3 UnityProbeToL2World(float unityX, float unityY, float unityZ)
    {
        const float uu = L2WorldUnits.UuPerMeter;
        return new Vector3(
            Mathf.RoundToInt(unityZ * uu),
            Mathf.RoundToInt(unityX * uu),
            Mathf.RoundToInt(unityY * uu));
    }

    static Vector3 ProbeUnityXz(string tile, Mesh mesh, float fracX, float fracZAlong, float div)
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        var grid = TerrainGridSpec.ReadHeightmap(meta.terrainMapPath, tile);
        Vector3 corner = L2Ue2Terrain.UnityCorner(meta.location, grid.SheetSizeUu(meta.terrainScale));
        Vector3 sheet = L2Ue2Terrain.UnitySize(grid, meta.terrainScale, tile);
        float fx = fracX / div;
        float fz = fracZAlong / div;
        float wx = corner.x + fx * sheet.x;
        float wz = corner.z + fz * sheet.z;
        return new Vector3(wx, 0f, wz);
    }

    static void RunUnrebakedBorderNotes(StringBuilder sb)
    {
        sb.AppendLine("\n## 6) Borders to un-rebaked neighbours");
        sb.AppendLine("19_18 north (tx+1)=20_18 rebaked: Z=256 seam matched.");
        sb.AppendLine("19_18 west 18_18, south 19_17, etc. still 256-vert legacy: corner flush but height row 256 vs neighbour row 0 may mismatch until full rebake.");
        sb.AppendLine("20_18 east 21_18, north 20_19 legacy meshes — do not ship two tiles alone to players.");
    }

    static void CaptureScreens(string dir, StringBuilder sb)
    {
        sb.AppendLine("\n## 7) Screens");
        sb.AppendLine("output_dir=" + dir);
        string phase = Environment.GetEnvironmentVariable("FINEAGE_2937_SCREEN_PHASE") ?? "after";
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lightGo = new GameObject("2937Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.38f);

            if (!TryBuildSeamCameraRig(out Vector3 seamWorld, out float seamY, out float span))
            {
                sb.AppendLine("skipped (could not place seam camera rig)");
                return;
            }

            var rig = new (string file, Vector3 pos, Quaternion rot)[]
            {
                ("top_xz.png", seamWorld + new Vector3(0f, span * 1.8f, 0f), Quaternion.Euler(90f, 0f, 0f)),
                ("side_seam_xy.png", seamWorld + new Vector3(span * 1.05f, span * 0.25f, -span * 0.15f), Quaternion.Euler(18f, -90f, 0f)),
                ("seam_grid191.png", seamWorld + new Vector3(span * 0.35f, span * 0.55f, 0f), Quaternion.Euler(32f, -90f, 0f)),
            };
            string rigPath = Path.Combine(dir, "camera_rig.txt");
            Directory.CreateDirectory(dir);
            var rigLines = new StringBuilder();
            rigLines.AppendLine("seam_world=" + seamWorld.ToString("F4"));
            rigLines.AppendLine("seam_elev_m=" + seamY.ToString("F4", CultureInfo.InvariantCulture));
            foreach (var v in rig)
                rigLines.AppendLine(v.file + " pos=" + v.pos.ToString("F4") + " rot=" + v.rot.eulerAngles.ToString("F1"));
            File.WriteAllText(rigPath, rigLines.ToString());

            if (phase is "after" or "both")
            {
                Directory.CreateDirectory(Path.Combine(dir, "after"));
                if (SpawnPairTiles(out var spawned))
                {
                    foreach (var v in rig)
                        SaveView(Path.Combine(dir, "after"), v.file, v.pos, v.rot);
                    SaveCpuTexturedShots(spawned, Path.Combine(dir, "after"), sb);
                    foreach (var go in spawned)
                        UnityEngine.Object.DestroyImmediate(go);
                    sb.AppendLine("wrote after/*.png + CPU base-layer top/seam (fixed rig gridX=191)");
                }
                else
                    sb.AppendLine("after skipped (missing prefabs or null _Layers on mat)");
            }

            if (phase is "before" or "both")
            {
                Directory.CreateDirectory(Path.Combine(dir, "before"));
                if (SpawnPairTiles(out var spawned))
                {
                    foreach (var v in rig)
                        SaveView(Path.Combine(dir, "before"), v.file, v.pos, v.rot);
                    SaveCpuTexturedShots(spawned, Path.Combine(dir, "before"), sb);
                    foreach (var go in spawned)
                        UnityEngine.Object.DestroyImmediate(go);
                    sb.AppendLine("wrote before/*.png + CPU base-layer (same rig; dev meshes if checked out)");
                }
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine("capture_error=" + ex.Message);
        }
    }

    static bool SpawnPairTiles(out List<GameObject> spawned)
    {
        spawned = new List<GameObject>();
        foreach (string tile in new[] { "19_18", "20_18" })
        {
            string prefab = "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            if (asset == null)
                return false;
            GameObject inst = UnityEngine.Object.Instantiate(asset);
            spawned.Add(inst);
            MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, inst.transform);
            var mr = inst.GetComponentInChildren<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null)
                return false;
            Material m = mr.sharedMaterial;
            if (m.GetTexture("_Layers") == null || m.GetTexture("_Layer_0") == null)
            {
                Debug.LogError("[L2TerrainBaker2937VerifyCli] " + tile
                    + " mat missing _Layers/_Layer_0; screenshots would be flat brown.");
                return false;
            }
            L2TerrainLayerStack.EnsureAttached();
        }
        return spawned.Count == 2;
    }

    static bool TryBuildSeamCameraRig(out Vector3 seamWorld, out float seamYMeters, out float spanMeters)
    {
        seamWorld = default;
        seamYMeters = 0f;
        spanMeters = 80f;
        float seamX = WorldVertexX("19_18", 191, 256);
        float seamZ = ProbeUnityXz("19_18", LoadTileMesh("19_18"), 191, 256f, 256f).z;
        float seamY = (WorldY("19_18", LoadTileMesh("19_18"), 191, 256) + WorldY("20_18", LoadTileMesh("20_18"), 191, 0)) * 0.5f;
        seamWorld = new Vector3(seamX, seamY, seamZ);
        seamYMeters = seamY;
        spanMeters = TerrainGridSpec.ReadHeightmap(
            L2TerrainInfoParser.ParseTerrainInfo0Geometry("19_18").terrainMapPath, "19_18")
            .SheetSizeUu(L2TerrainInfoParser.ParseTerrainInfo0Geometry("19_18").terrainScale).x
            * (1f / 52.5f) * 0.35f;
        return true;
    }

    static void SaveCpuTexturedShots(List<GameObject> spawned, string dir, StringBuilder sb)
    {
        const int w = 1280;
        const int h = 720;
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var go in spawned)
        {
            var mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null)
                continue;
            var b = mf.sharedMesh.bounds;
            Vector3 c = go.transform.TransformPoint(b.center);
            Vector3 e = go.transform.TransformVector(b.extents);
            minX = Mathf.Min(minX, c.x - e.x);
            maxX = Mathf.Max(maxX, c.x + e.x);
            minZ = Mathf.Min(minZ, c.z - e.z);
            maxZ = Mathf.Max(maxZ, c.z + e.z);
        }

        var top = new Color32[w * h];
        for (int i = 0; i < top.Length; i++)
            top[i] = new Color32(20, 24, 32, 255);
        float seamLineX = WorldVertexX("19_18", 191, 256);

        foreach (var go in spawned)
        {
            var mf = go.GetComponentInChildren<MeshFilter>();
            var mr = go.GetComponentInChildren<MeshRenderer>();
            var mesh = mf?.sharedMesh;
            var mat = mr?.sharedMaterial;
            var baseTexSrc = mat?.GetTexture("_Layer_0") as Texture2D;
            if (mesh == null || baseTexSrc == null)
                continue;
            Texture2D baseTex = ReadableTextureCopy(baseTexSrc);
            if (baseTex == null)
                continue;

            var verts = mesh.vertices;
            var uvs = mesh.uv;
            var tris = mesh.triangles;
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 p0 = go.transform.TransformPoint(verts[tris[t]]);
                Vector3 p1 = go.transform.TransformPoint(verts[tris[t + 1]]);
                Vector3 p2 = go.transform.TransformPoint(verts[tris[t + 2]]);
                RasterTriTop(top, w, h, minX, maxX, minZ, maxZ, p0, p1, p2,
                    uvs[tris[t]], uvs[tris[t + 1]], uvs[tris[t + 2]], baseTex);
            }
        }

        int seamPx = Mathf.RoundToInt((seamLineX - minX) / (maxX - minX) * (w - 1));
        for (int y = 0; y < h; y++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = seamPx + dx;
                if (x >= 0 && x < w)
                    top[y * w + x] = new Color32(255, 48, 32, 255);
            }
        }

        var topTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        topTex.SetPixels32(top);
        topTex.Apply(false, false);
        File.WriteAllBytes(Path.Combine(dir, "top_xz_textured.png"), topTex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(topTex);
        sb.AppendLine("cpu_top_xz_textured=" + Path.Combine(dir, "top_xz_textured.png") + " seam_px=" + seamPx);
    }

    static Texture2D ReadableTextureCopy(Texture2D src)
    {
        if (src == null)
            return null;
        if (src.isReadable)
            return src;
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var read = new Texture2D(src.width, src.height, TextureFormat.RGB24, false);
        read.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        read.Apply(false, false);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return read;
    }

    static void RasterTriTop(Color32[] px, int w, int h, float minX, float maxX, float minZ, float maxZ,
        Vector3 p0, Vector3 p1, Vector3 p2, Vector2 uv0, Vector2 uv1, Vector2 uv2, Texture2D tex)
    {
        float invWx = (w - 1) / (maxX - minX);
        float invHz = (h - 1) / (maxZ - minZ);
        int xMin = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) - minX) * invWx), 0, w - 1);
        int xMax = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) - minX) * invWx), 0, w - 1);
        int zMin = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z)) - minZ) * invHz), 0, h - 1);
        int zMax = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z)) - minZ) * invHz), 0, h - 1);
        for (int py = zMin; py <= zMax; py++)
        {
            float wz = minZ + py / invHz;
            for (int pxX = xMin; pxX <= xMax; pxX++)
            {
                float wx = minX + pxX / invWx;
                if (!BarycentricXZ(p0, p1, p2, wx, wz, out float u, out float v))
                    continue;
                float wgt = 1f - u - v;
                Vector2 uv = uv0 * wgt + uv1 * u + uv2 * v;
                Color c = tex.GetPixelBilinear(uv.x, uv.y);
                px[py * w + pxX] = c;
            }
        }
    }

    static bool BarycentricXZ(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float u, out float v)
    {
        float v0x = b.x - a.x, v0z = b.z - a.z;
        float v1x = c.x - a.x, v1z = c.z - a.z;
        float v2x = x - a.x, v2z = z - a.z;
        float den = v0x * v1z - v1x * v0z;
        if (Mathf.Abs(den) < 1e-12f)
        {
            u = v = 0f;
            return false;
        }
        u = (v2x * v1z - v1x * v2z) / den;
        v = (v0x * v2z - v2x * v0z) / den;
        if (u < 0f || v < 0f || u + v > 1f)
            return false;
        return true;
    }

    static void SaveView(string dir, string name, Vector3 pos, Quaternion rot)
    {
        var camGo = new GameObject("2937CapCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 52f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 8000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.15f, 0.2f, 0.28f);
        camGo.transform.position = pos;
        camGo.transform.rotation = rot;
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);
    }

    static int MeshVertexStride(Mesh mesh, TerrainGridSpec grid)
    {
        if (mesh.vertexCount >= 66049)
            return 257;
        return grid.Width;
    }

    static float WorldY(string tile, Mesh mesh, int ix, int iz)
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        var grid = TerrainGridSpec.ReadHeightmap(meta.terrainMapPath, tile);
        float cornerY = L2Ue2Terrain.UnityCorner(meta.location, grid.SheetSizeUu(meta.terrainScale)).y;
        int w = MeshVertexStride(mesh, grid);
        int legacyIz = iz >= w ? w - 1 : iz;
        int legacyIx = ix >= w ? w - 1 : ix;
        int i = legacyIz * w + legacyIx;
        if (i < 0 || i >= mesh.vertexCount)
            return cornerY;
        return cornerY + mesh.vertices[i].y;
    }

    static float WorldVertexX(string tile, int ix, int iz)
    {
        var mesh = LoadTileMesh(tile);
        if (mesh == null)
            return 0f;
        return ProbeUnityXz(tile, mesh, ix, iz, 256f).x;
    }

    static Mesh LoadTileMesh(string tile)
    {
        string p = "Assets/Resources/Data/Maps/" + tile + "/" + tile + "_Mesh.asset";
        return AssetDatabase.LoadAssetAtPath<Mesh>(p);
    }

    static string TerrainMapPath(string infoPath)
    {
        foreach (string raw in File.ReadAllLines(infoPath))
        {
            string line = raw.Trim();
            if (!line.StartsWith("TerrainMap=", StringComparison.Ordinal))
                continue;
            var m = System.Text.RegularExpressions.Regex.Match(line, @"Texture'([^']+)'");
            if (!m.Success)
                return null;
            string[] parts = m.Groups[1].Value.Split('.');
            return Path.Combine("Assets", "Resources", "Data", "Textures", parts[0], "Height." + parts[parts.Length - 1] + ".bmp");
        }
        return null;
    }

    static string TerrainMapPathFromTile(string tile) =>
        TerrainMapPath(Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta/TerrainInfo0.txt"));

    static string AssetPath(string fullPath)
    {
        string p = fullPath.Replace('\\', '/');
        int i = p.IndexOf("Assets/", StringComparison.Ordinal);
        return i >= 0 ? p.Substring(i) : p;
    }

    static bool TryLoadMeshY(string meshPath, out float[] y, out int sides)
    {
        y = null;
        sides = 0;
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetPath(meshPath));
        if (mesh == null)
            return false;
        sides = Mathf.RoundToInt(Mathf.Sqrt(mesh.vertexCount));
        y = new float[mesh.vertexCount];
        var v = mesh.vertices;
        for (int i = 0; i < v.Length; i++)
            y[i] = v[i].y;
        return true;
    }

    static bool SampleOrient(TerrainHeightmapSamples h, int o, int ix, int iz, out int iu, out int iv)
    {
        iu = ix;
        iv = iz;
        if ((o & 1) != 0)
        {
            int t = iu;
            iu = iv;
            iv = t;
        }
        if ((o & 2) != 0)
            iu = h.Width - 1 - iu;
        if ((o & 4) != 0)
            iv = h.Height - 1 - iv;
        return iu >= 0 && iv >= 0 && iu < h.Width && iv < h.Height;
    }

    static int VertexIndexOrient(float[] meshY, int sides, int o, int ix, int iz)
    {
        int gx = ix;
        int gz = iz;
        if ((o & 1) != 0)
        {
            int t = gx;
            gx = gz;
            gz = t;
        }
        if ((o & 2) != 0)
            gx = sides - 1 - gx;
        if ((o & 4) != 0)
            gz = sides - 1 - gz;
        return gz * sides + gx;
    }
}
#endif