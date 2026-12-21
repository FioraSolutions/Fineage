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
/// Automated global walk-surface audit comparing server L2J geodata walkable cells
/// against Unity walkable colliders (Terrain + StaticMesh + BSP) AND visible render meshes.
///
/// Run via:
///   Unity -batchmode -quit -nographics -projectPath l2-unity -executeMethod L2WorldWalkSurfaceAuditCli.RunCli
/// Env vars:
///   FINEAGE_GEODATA_DIR  - path to folder containing XX_YY.l2j files
///   FINEAGE_AUDIT_TILES  - optional comma-separated list of tiles (default: all shipped Maps/XX_YY)
///   FINEAGE_AUDIT_OUT    - optional path to write full report (default: /tmp/fineage_walk_audit.txt)
///   FINEAGE_AUDIT_STEP   - sampling step in geodata cells for Complex/Multi blocks (default: 4)
/// </summary>
public static class L2WorldWalkSurfaceAuditCli
{
    const int RegionBlocks = 256;
    const int CellSize = 16;
    const int TileZeroX = 20;
    const int TileZeroY = 18;
    const int TileSize = 32768;

    const byte BlockFlat = 0;
    const byte BlockComplex = 1;
    const byte BlockMulti = 2;

    // L2J/L2OFF geodata stores Z ~32 UU (~0.61 m) above the visual floor surface.
    const float L2GeoZOffsetUu = 32f;

    const float ProbeUpMeters = 2.5f;
    const float ProbeDownMeters = 6.0f;
    const float SinkThresholdMeters = 0.50f;
    const float FloatThresholdMeters = 0.70f;
    const float MissingThresholdMeters = 2.2f;
    const float VisibleSinkGapMeters = 0.25f;

    const int ShadowRenderLayer = 30;

    struct FlaggedCell
    {
        public string Kind; // VIS_SINK, MISSING, SINK, FLOAT
        public int L2X;
        public int L2Y;
        public int GeoZ;
        public float ExpectedY;
        public float HitY;
        public float Delta;
        public string HitCollider;
        public string VisibleMesh;
    }

    struct Cluster
    {
        public string Tile;
        public string Kind;
        public int CellCount;
        public float AvgL2X;
        public float AvgL2Y;
        public float AvgGeoZ;
        public float WorstDelta;
        public float AvgDelta;
        public string TopHitCollider;
        public string TopVisibleMesh;
        public string NearestStaticMesh;
    }

    public static void RunCli()
    {
        int exitCode = 0;
        try
        {
            string geoDir = Environment.GetEnvironmentVariable("FINEAGE_GEODATA_DIR");
            if (string.IsNullOrWhiteSpace(geoDir))
                geoDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Fineage-Backend/data/geodata"));
            string outPath = Environment.GetEnvironmentVariable("FINEAGE_AUDIT_OUT");
            if (string.IsNullOrWhiteSpace(outPath))
                outPath = "/tmp/fineage_walk_audit.txt";
            string tilesEnv = Environment.GetEnvironmentVariable("FINEAGE_AUDIT_TILES");
            int step = 4;
            string stepEnv = Environment.GetEnvironmentVariable("FINEAGE_AUDIT_STEP");
            if (!string.IsNullOrWhiteSpace(stepEnv) && int.TryParse(stepEnv, out int parsedStep) && parsedStep >= 1)
                step = parsedStep;

            string mapsRoot = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/Resources/Data/Maps");
            List<string> tiles = new List<string>();
            if (!string.IsNullOrWhiteSpace(tilesEnv))
            {
                foreach (string t in tilesEnv.Split(','))
                {
                    string s = t.Trim();
                    if (s.Length > 0) tiles.Add(s);
                }
            }
            else
            {
                foreach (string dir in Directory.GetDirectories(mapsRoot))
                {
                    string name = Path.GetFileName(dir);
                    if (IsTileName(name))
                        tiles.Add(name);
                }
                tiles.Sort(StringComparer.Ordinal);
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== Fineage Global Walk-Surface Audit (Calibrated + Visible-Mesh Sink Detector) ===");
            sb.AppendLine("GeodataDir: " + geoDir);
            sb.AppendLine("Tiles: " + tiles.Count + ", Complex/Multi step: " + step + ", GeoZOffsetUu: " + L2GeoZOffsetUu);

            int totalSampled = 0, totalVisSink = 0, totalMissing = 0, totalSink = 0, totalFloat = 0;
            var allClusters = new List<Cluster>();
            var visSinkByMesh = new Dictionary<string, int>();

            foreach (string tile in tiles)
            {
                string l2jPath = Path.Combine(geoDir, tile + ".l2j");
                if (!File.Exists(l2jPath))
                {
                    sb.AppendLine("[SKIP] " + tile + " (no " + l2jPath + ")");
                    continue;
                }

                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var spawned = new List<GameObject>();
                var smBounds = new List<(string name, Bounds bounds)>();
                int shadowCount = 0;
                try
                {
                    shadowCount = LoadTilePrefabsWithShadowRenderColliders(tile, spawned, smBounds);
                    Physics.SyncTransforms();

                    if (tile == "18_14")
                        AppendOrcWeaponShopDenseScan(sb);

                    var flagged = AuditTile(tile, l2jPath, step,
                        out int sampled, out int visSink, out int missing, out int sink, out int flt, visSinkByMesh);
                    totalSampled += sampled;
                    totalVisSink += visSink;
                    totalMissing += missing;
                    totalSink += sink;
                    totalFloat += flt;

                    var clusters = ClusterFlagged(tile, flagged, smBounds);
                    allClusters.AddRange(clusters);

                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "[TILE {0}] shadows={1} sampled={2} visSink={3} missing={4} sink={5} float={6} clusters={7}",
                        tile, shadowCount, sampled, visSink, missing, sink, flt, clusters.Count));
                    foreach (var c in clusters.Where(x => x.Kind == "VIS_SINK").OrderByDescending(x => x.CellCount).Take(10))
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "  [VIS_SINK] cells={0,4} L2=({1:F0},{2:F0},{3:F0}) worst={4:+0.00;-0.00}m avg={5:+0.00;-0.00}m visMesh={6} walkHit={7}",
                            c.CellCount, c.AvgL2X, c.AvgL2Y, c.AvgGeoZ, c.WorstDelta, c.AvgDelta, c.TopVisibleMesh, c.TopHitCollider));
                    }
                }
                finally
                {
                    foreach (var go in spawned)
                        if (go != null) UnityEngine.Object.DestroyImmediate(go);
                }
            }

            sb.AppendLine("\n=== GLOBAL SUMMARY ===");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "Total tiles={0} sampled={1} visSink={2} missing={3} sink={4} float={5} clusters={6}",
                tiles.Count, totalSampled, totalVisSink, totalMissing, totalSink, totalFloat, allClusters.Count));

            sb.AppendLine("\n=== TOP 40 VISIBLE-MESH SINK OFFENDERS (BY MESH NAME) ===");
            foreach (var kv in visSinkByMesh.OrderByDescending(x => x.Value).Take(40))
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,6} cells  {1}", kv.Value, kv.Key));

            sb.AppendLine("\n=== TOP 40 VIS_SINK CLUSTERS GLOBALLY ===");
            foreach (var c in allClusters.Where(x => x.Kind == "VIS_SINK").OrderByDescending(x => x.CellCount).Take(40))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0} [VIS_SINK] cells={1,4} L2=({2:F0},{3:F0},{4:F0}) worst={5:+0.00;-0.00}m avg={6:+0.00;-0.00}m visMesh={7} walkHit={8}",
                    c.Tile, c.CellCount, c.AvgL2X, c.AvgL2Y, c.AvgGeoZ, c.WorstDelta, c.AvgDelta, c.TopVisibleMesh, c.TopHitCollider));
            }

            sb.AppendLine("\n=== TOP 30 SINK CLUSTERS (NON-VIS_SINK) GLOBALLY ===");
            foreach (var c in allClusters.Where(x => x.Kind == "SINK").OrderByDescending(x => x.CellCount).Take(30))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0} [SINK    ] cells={1,4} L2=({2:F0},{3:F0},{4:F0}) worst={5:+0.00;-0.00}m avg={6:+0.00;-0.00}m walkHit={7} near={8}",
                    c.Tile, c.CellCount, c.AvgL2X, c.AvgL2Y, c.AvgGeoZ, c.WorstDelta, c.AvgDelta, c.TopHitCollider, c.NearestStaticMesh));
            }

            sb.AppendLine("\n=== TOP 30 MISSING CLUSTERS GLOBALLY ===");
            foreach (var c in allClusters.Where(x => x.Kind == "MISSING").OrderByDescending(x => x.CellCount).Take(30))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0} [MISSING ] cells={1,4} L2=({2:F0},{3:F0},{4:F0}) near={5}",
                    c.Tile, c.CellCount, c.AvgL2X, c.AvgL2Y, c.AvgGeoZ, c.NearestStaticMesh));
            }

            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[WalkAudit] Wrote report to " + outPath + " (visSink=" + totalVisSink + ", clusters=" + allClusters.Count + ")");
        }
        catch (Exception ex)
        {
            Debug.LogError("[WalkAudit] FAILED: " + ex);
            exitCode = 1;
        }
        EditorApplication.Exit(exitCode);
    }

    static bool IsTileName(string s)
    {
        int u = s.IndexOf('_');
        if (u <= 0 || u >= s.Length - 1) return false;
        return int.TryParse(s.Substring(0, u), out _) && int.TryParse(s.Substring(u + 1), out _);
    }

    static int LoadTilePrefabsWithShadowRenderColliders(
        string tile,
        List<GameObject> spawned,
        List<(string name, Bounds bounds)> smBounds)
    {
        int shadowCount = 0;
        LayerMask walkable = WorldPlacement.CurrentWalkableMask;
        string tileRoot = "Assets/Resources/Data/Maps/" + tile;
        string[] paths =
        {
            tileRoot + "/" + tile + ".prefab",
            tileRoot + "/Brushes.prefab",
            tileRoot + "/StaticMeshes.prefab",
        };
        GameObject shadowRoot = new GameObject("_AuditShadowRenderColliders");
        spawned.Add(shadowRoot);

        foreach (string p in paths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (prefab == null) continue;
            GameObject inst = UnityEngine.Object.Instantiate(prefab);
            spawned.Add(inst);
            if (p.EndsWith("/" + tile + ".prefab", StringComparison.Ordinal))
            {
                MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, inst.transform);
                inst.transform.rotation = prefab.transform.rotation;
            }

            if (!p.EndsWith("/StaticMeshes.prefab", StringComparison.Ordinal))
                continue;

            foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                GameObject go = mf.gameObject;
                if (!go.activeInHierarchy || go.name == "L2WaterVolumes") continue;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                smBounds.Add((go.name, mr.bounds));

                // Create a shadow collider on ShadowRenderLayer whenever the object's walkable collider
                // is absent, disabled, on a non-walkable layer, or uses a different mesh (e.g. stripped *_solid.asset).
                MeshCollider mc = go.GetComponent<MeshCollider>();
                bool isWalkableLayer = ((walkable.value & (1 << go.layer)) != 0);
                bool hasFullWalkCollider = isWalkableLayer && mc != null && mc.enabled && mc.sharedMesh == mf.sharedMesh;
                if (!hasFullWalkCollider)
                {
                    string reason = !isWalkableLayer ? "L" + go.layer
                        : (mc == null ? "noMC" : (!mc.enabled ? "disMC" : "solidSub"));
                    GameObject sh = new GameObject(go.name + "[" + reason + "]");
                    sh.layer = ShadowRenderLayer;
                    sh.transform.SetParent(shadowRoot.transform, false);
                    sh.transform.position = go.transform.position;
                    sh.transform.rotation = go.transform.rotation;
                    sh.transform.localScale = go.transform.lossyScale;
                    MeshCollider smc = sh.AddComponent<MeshCollider>();
                    smc.sharedMesh = mf.sharedMesh;
                    shadowCount++;
                }
            }
        }
        return shadowCount;
    }

    static void AppendOrcWeaponShopDenseScan(StringBuilder sb)
    {
        sb.AppendLine("--- Orc Village Weapon & Armor Shop (18_14) dense scan (0.5m grid around Orc_SH) ---");
        LayerMask walkable = WorldPlacement.CurrentWalkableMask;
        int shadowMask = 1 << ShadowRenderLayer;
        float invUu = 1f / L2WorldUnits.UuPerMeter;
        float expectedY = (-216f - L2GeoZOffsetUu) * invUu; // ~ -4.72m

        // Scan 20m x 20m around Orc_SH (-44217, -111707) at 0.5m step
        float cx = -111707f * invUu;
        float cz = -44217f * invUu;
        int visGaps = 0;
        var gapSamples = new List<string>();
        for (float dx = -10f; dx <= 10f; dx += 0.5f)
        {
            for (float dz = -10f; dz <= 10f; dz += 0.5f)
            {
                float ux = cx + dx;
                float uz = cz + dz;
                var wHits = Physics.RaycastAll(new Vector3(ux, expectedY + 2f, uz), Vector3.down, 5f, walkable, QueryTriggerInteraction.Ignore);
                float walkY = float.NaN;
                string walkName = "NONE";
                float bestD = float.MaxValue;
                foreach (var h in wHits)
                {
                    if (h.normal.y < 0.5f) continue;
                    float d = Mathf.Abs(h.point.y - expectedY);
                    if (d < bestD) { bestD = d; walkY = h.point.y; walkName = h.collider.name; }
                }
                var sHits = Physics.RaycastAll(new Vector3(ux, expectedY + 2f, uz), Vector3.down, 5f, shadowMask, QueryTriggerInteraction.Ignore);
                foreach (var sh in sHits)
                {
                    if (sh.normal.y < 0.65f) continue;
                    if (Mathf.Abs(sh.point.y - expectedY) > 1.2f) continue;
                    if (float.IsNaN(walkY) || sh.point.y - walkY >= 0.15f)
                    {
                        visGaps++;
                        if (gapSamples.Count < 10)
                            gapSamples.Add(string.Format(CultureInfo.InvariantCulture,
                                "  gap L2=({0:F0},{1:F0}) vis={2}@{3:F2} walk={4}@{5:F2} diff={6:+0.00}m",
                                uz * L2WorldUnits.UuPerMeter, ux * L2WorldUnits.UuPerMeter, sh.collider.name, sh.point.y, walkName, walkY, sh.point.y - walkY));
                        break;
                    }
                }
            }
        }
        sb.AppendLine("  Orc_SH dense scan visible-vs-walkable gaps (>=0.15m): " + visGaps);
        foreach (string s in gapSamples) sb.AppendLine(s);
    }

    static List<FlaggedCell> AuditTile(
        string tile, string l2jPath, int complexStep,
        out int sampled, out int visSink, out int missing, out int sink, out int flt,
        Dictionary<string, int> visSinkByMesh)
    {
        string[] parts = tile.Split('_');
        int rx = int.Parse(parts[0], CultureInfo.InvariantCulture);
        int ry = int.Parse(parts[1], CultureInfo.InvariantCulture);
        int worldMinX = (rx - TileZeroX) * TileSize;
        int worldMinY = (ry - TileZeroY) * TileSize;

        byte[] data = File.ReadAllBytes(l2jPath);
        int p = 0;
        LayerMask walkable = WorldPlacement.CurrentWalkableMask;
        int shadowMask = 1 << ShadowRenderLayer;
        int waterLayer = LayerMask.NameToLayer("Water");
        float invUu = 1f / L2WorldUnits.UuPerMeter;

        sampled = 0; visSink = 0; missing = 0; sink = 0; flt = 0;
        var flagged = new List<FlaggedCell>();
        var hitsBuf = new RaycastHit[32];
        var shadowBuf = new RaycastHit[16];

        for (int bx = 0; bx < RegionBlocks; bx++)
        {
            for (int by = 0; by < RegionBlocks; by++)
            {
                byte t = data[p++];
                if (t == BlockFlat)
                {
                    short h = BitConverter.ToInt16(data, p);
                    p += 2;
                    if ((bx & 3) == 0 && (by & 3) == 0)
                    {
                        int lx = (bx << 3) + 4;
                        int ly = (by << 3) + 4;
                        CheckCell(worldMinX + lx * CellSize + 8, worldMinY + ly * CellSize + 8, h, invUu,
                            walkable, shadowMask, waterLayer, hitsBuf, shadowBuf,
                            ref sampled, ref visSink, ref missing, ref sink, ref flt, flagged, visSinkByMesh);
                    }
                }
                else if (t == BlockComplex)
                {
                    int blockStart = p;
                    p += 128;
                    for (int cx = 0; cx < 8; cx += complexStep)
                    {
                        for (int cy = 0; cy < 8; cy += complexStep)
                        {
                            int cellIdx = (cx << 3) + cy;
                            short raw = BitConverter.ToInt16(data, blockStart + cellIdx * 2);
                            if ((raw & 0x0F) == 0) continue;
                            short h = (short)((short)(raw & 0xFFF0) >> 1);
                            int lx = (bx << 3) + cx;
                            int ly = (by << 3) + cy;
                            CheckCell(worldMinX + lx * CellSize + 8, worldMinY + ly * CellSize + 8, h, invUu,
                                walkable, shadowMask, waterLayer, hitsBuf, shadowBuf,
                                ref sampled, ref visSink, ref missing, ref sink, ref flt, flagged, visSinkByMesh);
                        }
                    }
                }
                else if (t == BlockMulti)
                {
                    for (int cx = 0; cx < 8; cx++)
                    {
                        for (int cy = 0; cy < 8; cy++)
                        {
                            byte layers = data[p++];
                            bool wantSample = (cx % complexStep == 0) && (cy % complexStep == 0);
                            for (int l = 0; l < layers; l++)
                            {
                                short raw = BitConverter.ToInt16(data, p);
                                p += 2;
                                if (!wantSample || (raw & 0x0F) == 0) continue;
                                short h = (short)((short)(raw & 0xFFF0) >> 1);
                                int lx = (bx << 3) + cx;
                                int ly = (by << 3) + cy;
                                CheckCell(worldMinX + lx * CellSize + 8, worldMinY + ly * CellSize + 8, h, invUu,
                                    walkable, shadowMask, waterLayer, hitsBuf, shadowBuf,
                                    ref sampled, ref visSink, ref missing, ref sink, ref flt, flagged, visSinkByMesh);
                            }
                        }
                    }
                }
                else
                {
                    throw new InvalidDataException("Bad l2j block type " + t + " in " + l2jPath + " at " + (p - 1));
                }
            }
        }
        return flagged;
    }

    static void CheckCell(
        int l2X, int l2Y, short geoZ, float invUu,
        LayerMask walkable, int shadowMask, int waterLayer,
        RaycastHit[] hitsBuf, RaycastHit[] shadowBuf,
        ref int sampled, ref int visSink, ref int missing, ref int sink, ref int flt,
        List<FlaggedCell> flagged, Dictionary<string, int> visSinkByMesh)
    {
        sampled++;
        float ux = l2Y * invUu;
        float expectedY = (geoZ - L2GeoZOffsetUu) * invUu;
        float uz = l2X * invUu;
        Vector3 rayOrigin = new Vector3(ux, expectedY + ProbeUpMeters, uz);
        float rayLen = ProbeUpMeters + ProbeDownMeters;

        int count = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, hitsBuf, rayLen, walkable, QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        float bestY = float.NaN;
        string bestName = "NONE";

        for (int i = 0; i < count; i++)
        {
            var h = hitsBuf[i];
            if (h.collider == null) continue;
            if (h.collider.gameObject.layer == waterLayer) continue;
            if (h.normal.y < 0.35f) continue;
            float d = Mathf.Abs(h.point.y - expectedY);
            if (d < bestDist)
            {
                bestDist = d;
                bestY = h.point.y;
                bestName = h.collider.name;
            }
        }

        // Direct sink check: is there a visible upward-facing floor mesh near expectedY that sits above our walkable hit?
        int sCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, shadowBuf, rayLen, shadowMask, QueryTriggerInteraction.Ignore);
        if (sCount > 0)
        {
            float bestVisY = float.NaN;
            string bestVisName = null;
            float bestVisDist = 1.0f;
            for (int i = 0; i < sCount; i++)
            {
                var sh = shadowBuf[i];
                if (sh.collider == null || sh.normal.y < 0.65f) continue;
                float d = Mathf.Abs(sh.point.y - expectedY);
                if (d < bestVisDist)
                {
                    bestVisDist = d;
                    bestVisY = sh.point.y;
                    bestVisName = sh.collider.name;
                }
            }
            if (bestVisName != null && (float.IsNaN(bestY) || (bestVisY - bestY) >= VisibleSinkGapMeters))
            {
                visSink++;
                visSinkByMesh.TryGetValue(bestVisName, out int c);
                visSinkByMesh[bestVisName] = c + 1;
                flagged.Add(new FlaggedCell
                {
                    Kind = "VIS_SINK",
                    L2X = l2X, L2Y = l2Y, GeoZ = geoZ,
                    ExpectedY = expectedY, HitY = bestY,
                    Delta = float.IsNaN(bestY) ? -99f : bestY - bestVisY,
                    HitCollider = bestName, VisibleMesh = bestVisName
                });
                return;
            }
        }

        if (float.IsNaN(bestY) || bestDist > MissingThresholdMeters)
        {
            missing++;
            flagged.Add(new FlaggedCell
            {
                Kind = "MISSING",
                L2X = l2X, L2Y = l2Y, GeoZ = geoZ,
                ExpectedY = expectedY, HitY = bestY, Delta = float.IsNaN(bestY) ? -99f : bestY - expectedY,
                HitCollider = bestName, VisibleMesh = ""
            });
            return;
        }

        float delta = bestY - expectedY;
        if (delta < -SinkThresholdMeters)
        {
            sink++;
            flagged.Add(new FlaggedCell
            {
                Kind = "SINK",
                L2X = l2X, L2Y = l2Y, GeoZ = geoZ,
                ExpectedY = expectedY, HitY = bestY, Delta = delta,
                HitCollider = bestName, VisibleMesh = ""
            });
        }
        else if (delta > FloatThresholdMeters)
        {
            flt++;
            flagged.Add(new FlaggedCell
            {
                Kind = "FLOAT",
                L2X = l2X, L2Y = l2Y, GeoZ = geoZ,
                ExpectedY = expectedY, HitY = bestY, Delta = delta,
                HitCollider = bestName, VisibleMesh = ""
            });
        }
    }

    static List<Cluster> ClusterFlagged(string tile, List<FlaggedCell> flagged, List<(string name, Bounds bounds)> smBounds)
    {
        var buckets = new Dictionary<(string kind, int gx, int gy), List<FlaggedCell>>();
        foreach (var f in flagged)
        {
            var key = (f.Kind, f.L2X >> 8, f.L2Y >> 8);
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<FlaggedCell>();
                buckets[key] = list;
            }
            list.Add(f);
        }

        var visited = new HashSet<(string kind, int gx, int gy)>();
        var clusters = new List<Cluster>();
        float invUu = 1f / L2WorldUnits.UuPerMeter;

        foreach (var kv in buckets)
        {
            if (visited.Contains(kv.Key)) continue;
            var queue = new Queue<(string kind, int gx, int gy)>();
            queue.Enqueue(kv.Key);
            visited.Add(kv.Key);
            var cells = new List<FlaggedCell>();
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                cells.AddRange(buckets[cur]);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var nb = (cur.kind, cur.gx + dx, cur.gy + dy);
                        if (buckets.ContainsKey(nb) && !visited.Contains(nb))
                        {
                            visited.Add(nb);
                            queue.Enqueue(nb);
                        }
                    }
                }
            }

            if (cells.Count < 2) continue;

            double sx = 0, sy = 0, sz = 0, sd = 0;
            float worst = 0;
            var hitCounts = new Dictionary<string, int>();
            var visCounts = new Dictionary<string, int>();
            foreach (var c in cells)
            {
                sx += c.L2X; sy += c.L2Y; sz += c.GeoZ; sd += c.Delta;
                if (Mathf.Abs(c.Delta) > Mathf.Abs(worst)) worst = c.Delta;
                hitCounts.TryGetValue(c.HitCollider, out int cnt);
                hitCounts[c.HitCollider] = cnt + 1;
                if (!string.IsNullOrEmpty(c.VisibleMesh))
                {
                    visCounts.TryGetValue(c.VisibleMesh, out int vc);
                    visCounts[c.VisibleMesh] = vc + 1;
                }
            }
            float avgX = (float)(sx / cells.Count);
            float avgY = (float)(sy / cells.Count);
            float avgZ = (float)(sz / cells.Count);
            Vector3 uPos = new Vector3(avgY * invUu, (avgZ - L2GeoZOffsetUu) * invUu, avgX * invUu);

            string topHit = hitCounts.OrderByDescending(x => x.Value).First().Key;
            string topVis = visCounts.Count > 0 ? visCounts.OrderByDescending(x => x.Value).First().Key : "";
            string nearSm = "none";
            float bestSmDist = 25f;
            foreach (var sm in smBounds)
            {
                float d = sm.bounds.SqrDistance(uPos);
                if (d < bestSmDist * bestSmDist)
                {
                    bestSmDist = Mathf.Sqrt(d);
                    nearSm = sm.name;
                }
            }

            clusters.Add(new Cluster
            {
                Tile = tile,
                Kind = kv.Key.kind,
                CellCount = cells.Count,
                AvgL2X = avgX,
                AvgL2Y = avgY,
                AvgGeoZ = avgZ,
                WorstDelta = worst,
                AvgDelta = (float)(sd / cells.Count),
                TopHitCollider = topHit,
                TopVisibleMesh = topVis,
                NearestStaticMesh = nearSm,
            });
        }
        return clusters;
    }
}
