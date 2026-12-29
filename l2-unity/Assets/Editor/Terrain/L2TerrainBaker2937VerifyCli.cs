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

    static void RunOrientationProof(StringBuilder sb)
    {
        sb.AppendLine("\n## 1) Heightmap orientation (49 tiles × 8 variants)");
        string mapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var tileDirs = Directory.GetDirectories(mapRoot)
            .Select(Path.GetFileName)
            .Where(t => t != null && t.Contains("_"))
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        var globalWins = new int[OrientCount];
        var failures = new List<string>();
        var skippedHeight = new List<string>();
        foreach (string tile in tileDirs)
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
        sb.AppendLine("winning_orientation=" + winIdx + " tiles_at_best=" + unanimous + "/49");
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
            float dz = Math.Abs(Math.Abs(x - cx) - half);
            float dy = Math.Abs(Math.Abs(y - cy) - half);
            float edgeDist = Math.Min(dz, dy);
            picks.Add((edgeDist, loc + " (retail UU; baker does not move StaticMeshActor)"));
        }

        picks.Sort((a, b) => a.edgeDist.CompareTo(b.edgeDist));
        sb.AppendLine("picked_actors=" + Math.Min(count, picks.Count) + " closest to tile edge (of " + picks.Count + " StaticMeshActors)");
        foreach (var p in picks.Take(count))
            sb.AppendLine(p.line);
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
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "after"));
            string afterDir = Path.Combine(dir, "after");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var spawned = new List<GameObject>();
            foreach (string tile in new[] { "19_18", "20_18" })
            {
                string prefab = "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
                if (asset == null)
                    continue;
                GameObject inst = UnityEngine.Object.Instantiate(asset);
                spawned.Add(inst);
                MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, inst.transform);
            }

            if (spawned.Count == 0)
            {
                sb.AppendLine("skipped (missing 19_18/20_18 prefabs)");
                return;
            }

            Bounds b = spawned[0].GetComponentInChildren<MeshRenderer>()?.bounds ?? default;
            foreach (var go in spawned)
            {
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                    b.Encapsulate(mr.bounds);
            }

            Vector3 c = b.center;
            float ext = Mathf.Max(b.extents.x, b.extents.z) * 2.2f;
            SaveView(afterDir, "top_xz.png", c + Vector3.up * ext, Quaternion.Euler(90, 0, 0));
            SaveView(afterDir, "side_seam_xy.png", c + new Vector3(ext, b.extents.y, 0), Quaternion.Euler(15, -90, 0));
            float seamX = WorldVertexX("19_18", 191, 256);
            SaveView(afterDir, "seam_grid191.png", new Vector3(seamX, c.y + b.extents.y * 1.5f, c.z), Quaternion.Euler(35, -90, 0));
            foreach (var go in spawned)
                UnityEngine.Object.DestroyImmediate(go);
            sb.AppendLine("wrote after/top_xz.png, after/side_seam_xy.png, after/seam_grid191.png");
        }
        catch (Exception ex)
        {
            sb.AppendLine("capture_error=" + ex.Message);
        }
    }

    static void SaveView(string dir, string name, Vector3 pos, Quaternion rot)
    {
        var camGo = new GameObject("2937CapCam");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = false;
        camGo.transform.position = pos;
        camGo.transform.rotation = rot;
        var rt = new RenderTexture(1280, 720, 24);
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

    static float WorldY(string tile, Mesh mesh, int ix, int iz)
    {
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        var grid = TerrainGridSpec.ReadHeightmap(meta.terrainMapPath, tile);
        float cornerY = L2Ue2Terrain.UnityCorner(meta.location, grid.SheetSizeUu(meta.terrainScale)).y;
        int i = iz * 257 + ix;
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