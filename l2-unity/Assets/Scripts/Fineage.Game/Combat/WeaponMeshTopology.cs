using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Audits LineageWeapons meshes. Original Interlude weapons are single-sided sheets and
/// rely on double-sided materials (_Cull 0); they must not be thickened with a solidify
/// shell (#2452: inflated meshes and black spikes from shell corners without UVs).
/// A mesh fails when it has no geometry or no UV0. The FBX-level UVIndex coverage and
/// solidify-shell checks live in scripts/check-weapon-mesh-topology.py.
/// </summary>
public static class WeaponMeshTopology
{
    public struct Report
    {
        public string AssetName;
        public int VertexCount;
        public int TriangleCount;
        public Vector3 BoundsSize;
        public float ThicknessRatio;
        public float OppositeNormalPairRatio;
        public int ZeroLengthNormals;
        public int FlippedNormals;
        public bool IsIntentionallyFlat;
        public bool HasUv;
        public bool IsDegenerate;

        public string FailureReason =>
            IsDegenerate
                ? (!HasUv ? "missing UV0; " : string.Empty)
                  + "verts=" + VertexCount
                  + " tris=" + TriangleCount
                : string.Empty;
    }

    public static bool IsIntentionallyFlatAsset(string meshName)
    {
        if (string.IsNullOrEmpty(meshName))
            return false;
        return meshName.EndsWith("_et", StringComparison.Ordinal)
            || meshName.EndsWith("_sh", StringComparison.Ordinal)
            || meshName.Contains("fishing_rod", StringComparison.Ordinal);
    }

    public static Report Analyze(Mesh mesh, string assetName = null)
    {
        var report = new Report { AssetName = assetName ?? (mesh != null ? mesh.name : null) };
        if (mesh == null)
        {
            report.IsDegenerate = true;
            return report;
        }

        report.IsIntentionallyFlat = IsIntentionallyFlatAsset(assetName ?? mesh.name);
        report.VertexCount = mesh.vertexCount;
        report.TriangleCount = mesh.triangles.Length / 3;
        report.BoundsSize = mesh.bounds.size;
        float longest = Mathf.Max(report.BoundsSize.x, Mathf.Max(report.BoundsSize.y, report.BoundsSize.z));
        float shortest = Mathf.Min(report.BoundsSize.x, Mathf.Min(report.BoundsSize.y, report.BoundsSize.z));
        report.ThicknessRatio = longest > 1e-6f ? shortest / longest : 0f;

        mesh.GetNormals(reportNormalsScratch);
        for (int i = 0; i < reportNormalsScratch.Count; i++)
        {
            if (reportNormalsScratch[i].sqrMagnitude < 1e-10f)
                report.ZeroLengthNormals++;
        }

        report.OppositeNormalPairRatio = ComputeOppositeNormalPairRatio(mesh);
        report.FlippedNormals = CountInconsistentWinding(mesh);
        bool hasGeometry = report.VertexCount > 0 && report.TriangleCount > 0;
        bool hasUv = mesh.uv != null && mesh.uv.Length == report.VertexCount;
        report.HasUv = hasUv;
        report.IsDegenerate = !hasGeometry || !hasUv;
        return report;
    }

    public static float ComputeOppositeNormalPairRatio(Mesh mesh)
    {
        if (mesh == null)
            return 0f;
        int[] tris = mesh.triangles;
        Vector3[] verts = mesh.vertices;
        int triCount = tris.Length / 3;
        if (triCount == 0)
            return 0f;

        triNormalsScratch.Clear();
        for (int t = 0; t < triCount; t++)
        {
            int o = t * 3;
            Vector3 n = ComputeTriangleNormal(verts, tris[o], tris[o + 1], tris[o + 2]);
            if (n.sqrMagnitude > 1e-12f)
                triNormalsScratch.Add(n.normalized);
        }

        int unmatched = 0;
        var used = new bool[triNormalsScratch.Count];
        for (int i = 0; i < triNormalsScratch.Count; i++)
        {
            if (used[i])
                continue;
            bool found = false;
            Vector3 n = triNormalsScratch[i];
            for (int j = i + 1; j < triNormalsScratch.Count; j++)
            {
                if (used[j])
                    continue;
                if (Vector3.Dot(n, triNormalsScratch[j]) < -0.85f)
                {
                    used[i] = true;
                    used[j] = true;
                    found = true;
                    break;
                }
            }

            if (!found)
                unmatched++;
        }

        return triNormalsScratch.Count > 0
            ? 1f - (float)unmatched / triNormalsScratch.Count
            : 0f;
    }

    static int CountInconsistentWinding(Mesh mesh)
    {
        mesh.GetNormals(reportNormalsScratch);
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        int bad = 0;
        for (int t = 0; t < tris.Length / 3; t++)
        {
            int o = t * 3;
            Vector3 face = ComputeTriangleNormal(verts, tris[o], tris[o + 1], tris[o + 2]);
            if (face.sqrMagnitude < 1e-12f)
                continue;
            Vector3 vertexNormal = reportNormalsScratch[tris[o]]
                + reportNormalsScratch[tris[o + 1]]
                + reportNormalsScratch[tris[o + 2]];
            if (vertexNormal.sqrMagnitude < 1e-12f)
                continue;
            if (Vector3.Dot(face.normalized, vertexNormal.normalized) < -0.2f)
                bad++;
        }

        return bad;
    }

    static readonly List<Vector3> reportNormalsScratch = new List<Vector3>(256);
    static readonly List<Vector3> triNormalsScratch = new List<Vector3>(512);


    static Vector3 ComputeTriangleNormal(Vector3[] verts, int a, int b, int c)
    {
        Vector3 ab = verts[b] - verts[a];
        Vector3 ac = verts[c] - verts[a];
        return Vector3.Cross(ab, ac);
    }
}
