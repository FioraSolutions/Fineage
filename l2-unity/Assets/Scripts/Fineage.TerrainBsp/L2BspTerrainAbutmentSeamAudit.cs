using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fineage.TerrainBsp
{
    /// <summary>
    /// Shared probes for elevated BSP walkways meeting terrain / fill geometry at abutments
    /// (#3119 Elven Village, reusable for other deck-to-ground seams).
    /// </summary>
    public static class L2BspTerrainAbutmentSeamAudit
    {
        /// <summary>Max air gap immediately under a walk deck lip before fill geometry must appear.</summary>
        public const float MaxDeckUndersideAirGapM = 0.35f;

        /// <summary>Max lateral distance before a low ray must hit solid BSP fill at the abutment.</summary>
        public const float MaxLateralApproachMissM = 0.55f;

        public readonly struct Probe
        {
            public readonly string Name;
            public readonly Vector3 DeckUe;
            /// <summary>Unity world direction from the bank toward the bridge deck (inward along approach).</summary>
            public readonly Vector3 InwardApproachUnityDir;

            public Probe(string name, float xUu, float yUu, float zUu, Vector3 inwardApproachUnityDir)
            {
                Name = name;
                DeckUe = new Vector3(xUu, yUu, zUu);
                InwardApproachUnityDir = inwardApproachUnityDir.sqrMagnitude > 1e-8f
                    ? inwardApproachUnityDir.normalized
                    : Vector3.zero;
            }
        }

        /// <summary>Retail Elven Village main stone bridge abutments on <c>21_19</c>.</summary>
        public static readonly Probe[] ElvenVillage21_19MainBridge =
        {
            new Probe("west_leg", 42159.7031f, 51768.3359f, -3043f, new Vector3(0f, 0f, 1f)),
            new Probe("east_leg", 48126.4883f, 52299.4102f, -3044f, new Vector3(0f, 0f, -1f)),
            new Probe("west_gate_bottom", 42920f, 51242f, -3022f, new Vector3(0f, 0f, 1f)),
            new Probe("east_gate_bottom", 47477.0977f, 51643.0469f, -3022f, new Vector3(0f, 0f, -1f)),
        };

        public static Vector3 UeToUnity(Vector3 ue) => VectorUtils.ConvertPosToUnity(ue);

        public static float MaxWalkDeckYInDisk(IReadOnlyList<Vector3> worldVertices, Vector3 centerUnity, float radiusM)
        {
            float best = float.NegativeInfinity;
            float r2 = radiusM * radiusM;
            for (int i = 0; i < worldVertices.Count; i++)
            {
                Vector3 v = worldVertices[i];
                Vector3 d = v - centerUnity;
                d.y = 0f;
                if (d.sqrMagnitude > r2)
                    continue;
                if (v.y > best)
                    best = v.y;
            }
            return best;
        }

        public static bool TryFirstDownwardHit(
            IReadOnlyList<Vector3> verts,
            IReadOnlyList<int[]> triangleSets,
            Vector3 origin,
            float maxDistanceM,
            out float hitY)
        {
            hitY = float.NaN;
            Vector3 dir = Vector3.down;
            float bestT = float.PositiveInfinity;
            for (int s = 0; s < triangleSets.Count; s++)
            {
                int[] tris = triangleSets[s];
                if (tris == null)
                    continue;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    if (RayHitTriangle(origin, dir, maxDistanceM, verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], out float t)
                        && t < bestT)
                        bestT = t;
                }
            }

            if (!float.IsFinite(bestT))
                return false;
            hitY = origin.y + dir.y * bestT;
            return true;
        }

        public static bool TryLateralApproachHit(
            IReadOnlyList<Vector3> verts,
            IReadOnlyList<int[]> triangleSets,
            Vector3 start,
            Vector3 direction,
            float maxDistanceM,
            out float hitDistanceM)
        {
            hitDistanceM = float.NaN;
            if (direction.sqrMagnitude < 1e-8f)
                return false;
            Vector3 dir = direction.normalized;
            float bestT = float.PositiveInfinity;
            for (int s = 0; s < triangleSets.Count; s++)
            {
                int[] tris = triangleSets[s];
                if (tris == null)
                    continue;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    if (RayHitTriangle(start, dir, maxDistanceM, verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], out float t)
                        && t < bestT)
                        bestT = t;
                }
            }

            if (!float.IsFinite(bestT))
                return false;
            hitDistanceM = bestT;
            return true;
        }

        public static List<int[]> GatherTriangleSets(Mesh mesh)
        {
            var sets = new List<int[]>(mesh.subMeshCount);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
                sets.Add(mesh.GetTriangles(sub));
            return sets;
        }

        /// <summary>
        /// Appends world-space triangles from child mesh filters near an abutment probe. Retail
        /// closes elevated bridge bank seams with static <c>O_E_Brg_*</c> fill actors in addition to BSP.
        /// </summary>
        public static void AppendStaticAbutmentFillNearProbe(
            GameObject staticMeshesRoot,
            Vector3 probeCenterUnity,
            float horizontalRadiusM,
            string[] meshNameSubstrings,
            List<Vector3> worldVertices,
            List<int[]> triangleSets)
        {
            if (staticMeshesRoot == null)
            {
                Debug.LogError("[L2BspTerrainAbutmentSeamAudit] AppendStaticAbutmentFillNearProbe: static mesh root is null");
                return;
            }

            if (meshNameSubstrings == null || meshNameSubstrings.Length == 0)
            {
                Debug.LogError("[L2BspTerrainAbutmentSeamAudit] AppendStaticAbutmentFillNearProbe: mesh name filter missing");
                return;
            }

            float r2 = horizontalRadiusM * horizontalRadiusM;
            MeshFilter[] filters = staticMeshesRoot.GetComponentsInChildren<MeshFilter>(true);
            for (int fi = 0; fi < filters.Length; fi++)
            {
                MeshFilter mf = filters[fi];
                if (mf == null || mf.sharedMesh == null)
                    continue;

                string name = mf.name ?? string.Empty;
                bool nameMatch = false;
                for (int si = 0; si < meshNameSubstrings.Length; si++)
                {
                    if (name.IndexOf(meshNameSubstrings[si], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        nameMatch = true;
                        break;
                    }
                }

                if (!nameMatch)
                    continue;

                Transform t = mf.transform;
                Bounds local = mf.sharedMesh.bounds;
                Vector3 worldCenter = t.TransformPoint(local.center);
                Vector3 horizontal = worldCenter - probeCenterUnity;
                horizontal.y = 0f;
                if (horizontal.sqrMagnitude > r2)
                    continue;

                AppendTransformedMesh(mf.sharedMesh, t, worldVertices, triangleSets);
            }
        }

        static void AppendTransformedMesh(
            Mesh mesh,
            Transform transform,
            List<Vector3> worldVertices,
            List<int[]> triangleSets)
        {
            Vector3[] localVerts = mesh.vertices;
            if (localVerts == null || localVerts.Length == 0)
                return;

            int vertBase = worldVertices.Count;
            for (int i = 0; i < localVerts.Length; i++)
                worldVertices.Add(transform.TransformPoint(localVerts[i]));

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] tris = mesh.GetTriangles(sub);
                if (tris == null || tris.Length == 0)
                    continue;
                var shifted = new int[tris.Length];
                for (int i = 0; i < tris.Length; i++)
                    shifted[i] = tris[i] + vertBase;
                triangleSets.Add(shifted);
            }
        }

        static bool RayHitTriangle(
            Vector3 origin,
            Vector3 dir,
            float maxDist,
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            out float t)
        {
            t = 0f;
            const float eps = 1e-6f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < eps)
                return false;
            float inv = 1f / det;
            Vector3 tv = origin - v0;
            float u = Vector3.Dot(tv, p) * inv;
            if (u < 0f || u > 1f)
                return false;
            Vector3 q = Vector3.Cross(tv, e1);
            float v = Vector3.Dot(dir, q) * inv;
            if (v < 0f || u + v > 1f)
                return false;
            float td = Vector3.Dot(e2, q) * inv;
            if (td < eps || td > maxDist)
                return false;
            t = td;
            return true;
        }
    }
}