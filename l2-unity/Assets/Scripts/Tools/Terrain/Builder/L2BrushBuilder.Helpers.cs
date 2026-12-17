#if (UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fineage.TerrainBsp;
using UnityEditor;
using UnityEngine;

public partial class L2BrushBuilder
{
    public static GameObject BuildBrushesFromT3d(string t3dAbsolutePath) {
        var bspBrushes = L2T3DBrushParser.ParseFile(t3dAbsolutePath);
        string tileAbs = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(t3dAbsolutePath))).Replace('\\', '/');
        string dataAbs = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
        if (tileAbs.StartsWith(dataAbs))
            return BuildMerged(bspBrushes, "Assets" + tileAbs.Substring(dataAbs.Length));
        return BuildMerged(bspBrushes, null);
    }

    /// <summary>
    /// The one brush-bake path (#2274): resolve every material BEFORE any
    /// geometry (a missing material throws pre-geometry), then carve each
    /// renderable add face with the exact plane-split CSG in UE2 order.
    /// Strict UVs: a texture without its original U/V size throws naming the
    /// texture — there is no 256x256 fallback.
    /// </summary>
    public static GameObject BuildMerged(IReadOnlyList<L2BspBrush> brushes, string tileAssetFolder) {
        string tileId = !string.IsNullOrEmpty(tileAssetFolder) ? Path.GetFileName(tileAssetFolder) : "unknown-tile";
        int brushCount = brushes != null ? brushes.Count : 0;

        // Pre-geometry material step: every renderable add-face texture must
        // resolve (committed .mat or props-chain build) before we emit verts.
        var resolver = L2BrushMaterialResolver.Create(tileId);
        var matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        var references = new List<(string Texture, string BrushName)>();
        for (int bi = 0; bi < brushCount; bi++) {
            L2BspBrush b = brushes[bi];
            if (b == null || string.Equals(b.csgOper, L2BspCsgCarver.CsgSubtract, StringComparison.Ordinal))
                continue;
            string skip = L2BspCsgCarver.UnusableReason(b);
            if (skip != null) continue;
            if (!string.Equals(b.csgOper, L2BspCsgCarver.CsgAdd, StringComparison.Ordinal)) continue;
            if (b.polygons == null) continue;
            foreach (L2BspPoly pd in b.polygons) {
                if (pd.vertices == null || pd.vertices.Length < 3) continue;
                if (!L2BspPolyFlags.ShouldRenderPolygon(pd.polyFlags, pd.texture)) continue;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(pd.texture)) continue;
                references.Add((pd.texture, b.name));
            }
        }
        resolver.ResolveAll(references);
        foreach (var (tex, brushName) in references)
            matCache[tex] = resolver.Resolve(tex, brushName);

        var subs = new Dictionary<Material, List<int>>();
        var colliderSubs = new List<int>();
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        int polyN = 0, skippedBrush = 0, carved = 0, subtractSkipped = 0, subtractN = 0;
        var portals = L2BspCsgCarver.CollectPortalCaps(brushes);
        var uvSizes = new Dictionary<Material, (int w, int h)>();
        // UE2 CSG order: a subtract cuts additive brushes that precede it, not ones added later.
        for (int bi = 0; bi < brushCount; bi++) {
            L2BspBrush b = brushes[bi];
            // World-space subtract brushes are valid at the origin (Brush5
            // contains the lobby FakeBackdrop shell). Only rendering is skipped.
            if (b != null && string.Equals(b.csgOper, L2BspCsgCarver.CsgSubtract, StringComparison.Ordinal)) {
                subtractSkipped++;
                continue;
            }
            string skip = L2BspCsgCarver.UnusableReason(b);
            if (skip != null) {
                skippedBrush++;
                if (skip != "brush flags not rendered")
                    Debug.LogError("[Brushes] skipped brush " + (b != null ? b.name : "null") + ": " + skip
                        + " (tile " + tileAssetFolder + ")");
                continue;
            }
            if (!string.Equals(b.csgOper, L2BspCsgCarver.CsgAdd, StringComparison.Ordinal)) {
                Debug.LogError("[Brushes] Unknown CsgOper on brush " + b.name + ": " + b.csgOper + " (tile " + tileAssetFolder + ")");
                skippedBrush++;
                continue;
            }
            Vector3 basePos = b.position - b.prePivot;
            var subtracts = new List<L2BspSubtractVolume>();
            for (int later = bi + 1; later < brushCount; later++)
                L2BspCsgCarver.AccumulateSubtract(brushes[later], subtracts, tileId);
            subtractN += subtracts.Count;
            foreach (L2BspPoly pd in b.polygons) {
                if (pd.vertices == null || pd.vertices.Length < 3) continue;
                if (!L2BspPolyFlags.ShouldRenderPolygon(pd.polyFlags, pd.texture)) continue;
                string tex = pd.texture;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(tex)) continue;
                Material mat = matCache[tex];
                // UV divisor = the original texture's U/V size (source PNG = mip 0 of
                // the .utx), not Unity's import size after maxTextureSize. Missing
                // size is a hard error naming the texture — no 256x256 fallback.
                if (!uvSizes.TryGetValue(mat, out var size)) {
                    var mt = mat != null && mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat != null ? mat.mainTexture : null;
                    if (L2BrushTexCoords.TrySourceSize(mt, out int sourceW, out int sourceH, out string sizeError)) {
                        size = (sourceW, sourceH);
                    } else {
                        throw new InvalidDataException("[Brushes] BSP texture " + tex + " on brush " + b.name
                            + " (tile " + tileAssetFolder + "): no original U/V size (" + sizeError
                            + "); extract the texture with its source dimensions and rebake");
                    }
                    uvSizes[mat] = size;
                }
                float tw = size.w, th = size.h;
                List<Vector3[]> pieces = L2BspCsgCarver.CarveFacePieces(b, pd, basePos, portals, subtracts);
                if (pieces == null)
                    continue;
                if (pieces.Count == 0)
                    continue;
                if (pieces.Count != 1)
                    carved++;
                bool collide = L2BspPolyFlags.ShouldCollide(pd.polyFlags);
                for (int piece = 0; piece < pieces.Count; piece++) {
                    Vector3[] local = pieces[piece];
                    if (local == null || local.Length < 3) continue;
                    int n = local.Length;
                    var w = new Vector3[n];
                    for (int i = 0; i < n; i++)
                        w[i] = VectorUtils.ConvertPosToUnity(basePos + local[i]);
                    Vector3 nrm = Vector3.Cross(w[1] - w[0], w[2] - w[0]);
                    for (int i = 3; nrm.sqrMagnitude < 1e-10f && i < n; i++)
                        nrm = Vector3.Cross(w[1] - w[0], w[i] - w[0]);
                    if (nrm.sqrMagnitude < 1e-10f) continue;
                    nrm.Normalize();
                    if (!subs.TryGetValue(mat, out var tris)) subs[mat] = tris = new List<int>();
                    int colliderStart = verts.Count;
                    for (int side = 0; side < L2BspBrushMeshEmit.SidesPerFace; side++) {
                        int s0 = verts.Count;
                        for (int i = 0; i < n; i++) {
                            verts.Add(w[i]);
                            norms.Add(side == 0 ? nrm : -nrm);
                            uvs.Add(L2BrushTexCoords.Project(local[i], pd.origin, pd.textureU, pd.textureV, tw, th));
                        }
                        for (int i = 1; i < n - 1; i++) {
                            if (side == 0) { tris.Add(s0); tris.Add(s0 + i); tris.Add(s0 + i + 1); }
                            else { tris.Add(s0); tris.Add(s0 + i + 1); tris.Add(s0 + i); }
                        }
                    }
                    if (collide) {
                        for (int i = colliderStart; i < verts.Count; i++)
                            colliderSubs.Add(i);
                    }
                    polyN++;
                }
            }
        }
        GameObject root = new GameObject("Brushes");
        if (polyN == 0) {
            Debug.Log("[Brushes] no BSP polys (" + brushes.Count + " brushes, skipped " + skippedBrush
                      + ", subtract brushes kept for CSG only: " + subtractSkipped + ")");
            return root;
        }

        var mesh = new Mesh { name = (tileAssetFolder != null ? Path.GetFileName(tileAssetFolder) : "tile") + "_BSP", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs);
        var mats = subs.Keys.ToList();
        mesh.subMeshCount = mats.Count;
        for (int i = 0; i < mats.Count; i++) mesh.SetTriangles(subs[mats[i]], i);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();

        Mesh colliderMesh = mesh;
        if (colliderSubs.Count == 0) {
            Debug.LogWarning("[Brushes] no solid BSP collision polygons; MeshCollider uses full render mesh");
        } else if (colliderSubs.Count > 0 && colliderSubs.Count < verts.Count) {
            colliderMesh = new Mesh { name = mesh.name + "_Collider", indexFormat = mesh.indexFormat };
            colliderMesh.SetVertices(verts);
            colliderMesh.SetNormals(norms);
            colliderMesh.SetTriangles(colliderSubs, 0);
            colliderMesh.RecalculateBounds();
        }

        if (!string.IsNullOrEmpty(tileAssetFolder)) {
            string meshPath = tileAssetFolder + "/Brushes_Mesh.asset";
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            Mesh transientMesh = mesh;
            mesh = L2BakedAssetWriter.WriteInPlace(mesh, meshPath);
            // Provenance stamp (#2274): SHA-256 of the carver/resolver/builder
            // sources + hash/order of the exact brush list this mesh was carved
            // from. The EditMode guard fails any committed bake without a
            // matching stamp, so a stale pre-CSG bake can never ship silently
            // as solid additive boxes again.
            var stamp = L2BspBrushBakeStamp.BuildStamp(brushes, projectRoot);
            string stampPath = L2BspBrushBakeStamp.Write(tileAssetFolder, stamp, projectRoot);
            Debug.Log("[Brushes] bake stamp brushes " + stamp.BrushCount
                      + " (subtract " + stamp.SubtractBrushCount + ") sha256 " + stamp.BrushesSha256
                      + " algo " + stamp.AlgorithmSha256
                      + " -> " + stampPath);
            // The collider shares the render mesh when the tile has no separate solid subset; it must
            // follow the stored asset, not the transient object the in-place write copied from.
            if (ReferenceEquals(colliderMesh, transientMesh))
                colliderMesh = mesh;
        }

        var go = new GameObject("BSP");
        go.transform.SetParent(root.transform, false);
        int layer = LayerMask.NameToLayer("Brush"); if (layer < 0) layer = LayerMask.NameToLayer("StaticMesh");
        if (layer >= 0) { go.layer = layer; root.layer = layer; }
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer bspRenderer = go.AddComponent<MeshRenderer>();
        bspRenderer.sharedMaterials = mats.ToArray();
        L2BspBrushShadowCasting.ApplyToRenderer(bspRenderer);
        go.AddComponent<MeshCollider>().sharedMesh = colliderMesh;
        go.isStatic = true;
        Debug.Log("[Brushes] BSP polys " + polyN + ", carve cuts " + carved + ", portal caps " + portals.Count
                  + ", subtract volumes " + subtractN + ", materials " + mats.Count + ", brushes " + brushes.Count
                  + " (skipped " + skippedBrush + ", subtract-not-rendered " + subtractSkipped + ")");
        return root;
    }
}
#endif
