using UnityEngine;

/// <summary>
/// Blade tip/base from mesh vertices on the dominant axis (Refs #3021).
/// FBX <c>Sword_Tip</c>/<c>Sword_Base</c> sit on bound extremes but names are not trusted when
/// they disagree with taper (Infinity swords 6611/6612).
/// </summary>
public static class WeaponBladeGeometry
{
    const float EndBandFraction = 0.08f;
    const float TaperRatio = 0.85f;

    public struct BladeEnds
    {
        public Vector3 TipInRoot;
        public Vector3 BaseInRoot;
        public Vector3 AlongInRoot;
        public float SpanMeters;
        public bool TipFromTaper;
        /// <summary>0=X, 1=Y, 2=Z dominant axis used for taper.</summary>
        public int DominantAxisIndex;
    }

    /// <summary>Root-local blade direction base→tip from mesh geometry (dominant axis + end taper).</summary>
    public static bool TryComputeBladeEndsInRoot(Transform weaponRoot, out BladeEnds ends)
    {
        ends = default;
        if (weaponRoot == null)
            return false;

        if (!TryGetMeshVerticesInRoot(weaponRoot, out Vector3[] verts))
            return false;

        if (!TryComputeFromVertices(verts, out ends))
            return false;

        return ends.SpanMeters > 1e-6f;
    }

    /// <summary>Returns true when geometry along disagrees with marker-derived along (dot &lt; 0).</summary>
    public static bool MarkersOpposeGeometry(Vector3 markerTipInRoot, Vector3 markerBaseInRoot, in BladeEnds geometry)
    {
        Vector3 markerAlong = markerTipInRoot - markerBaseInRoot;
        if (markerAlong.sqrMagnitude < 1e-12f || geometry.AlongInRoot.sqrMagnitude < 1e-12f)
            return false;
        return Vector3.Dot(markerAlong.normalized, geometry.AlongInRoot.normalized) < 0f;
    }

    public static bool TryComputeFromVertices(Vector3[] vertsInRoot, out BladeEnds ends)
    {
        ends = default;
        if (vertsInRoot == null || vertsInRoot.Length < 8)
            return false;

        int axis = DominantAxis(vertsInRoot);
        float mn = MinOnAxis(vertsInRoot, axis);
        float mx = MaxOnAxis(vertsInRoot, axis);
        float span = mx - mn;
        if (span < 1e-6f)
            return false;

        float band = Mathf.Max(span * EndBandFraction, 1e-5f);
        float lowCross = EndCrossSection(vertsInRoot, axis, mn, mn + band);
        float highCross = EndCrossSection(vertsInRoot, axis, mx - band, mx);

        bool tipAtMax;
        if (lowCross < highCross * TaperRatio)
            tipAtMax = false;
        else if (highCross < lowCross * TaperRatio)
            tipAtMax = true;
        else
            tipAtMax = Mathf.Abs(mx) >= Mathf.Abs(mn);

        Vector3 minEnd = AxisPoint(axis, mn, vertsInRoot);
        Vector3 maxEnd = AxisPoint(axis, mx, vertsInRoot);
        ends.TipInRoot = tipAtMax ? maxEnd : minEnd;
        ends.BaseInRoot = tipAtMax ? minEnd : maxEnd;
        ends.AlongInRoot = ends.TipInRoot - ends.BaseInRoot;
        ends.SpanMeters = span;
        ends.DominantAxisIndex = axis;
        ends.TipFromTaper = lowCross < highCross * TaperRatio || highCross < lowCross * TaperRatio;
        return true;
    }

    static bool TryGetMeshVerticesInRoot(Transform weaponRoot, out Vector3[] vertsInRoot)
    {
        vertsInRoot = null;
        Mesh mesh = null;
        Transform meshXf = null;
        MeshFilter mf = weaponRoot.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            mesh = mf.sharedMesh;
            meshXf = mf.transform;
        }
        else
        {
            SkinnedMeshRenderer smr = weaponRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || smr.sharedMesh == null)
                return false;
            mesh = smr.sharedMesh;
            meshXf = smr.transform;
        }

        Vector3[] local = mesh.vertices;
        vertsInRoot = new Vector3[local.Length];
        for (int i = 0; i < local.Length; i++)
            vertsInRoot[i] = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(local[i]));
        return true;
    }

    static int DominantAxis(Vector3[] verts)
    {
        Vector3 mn = verts[0];
        Vector3 mx = verts[0];
        for (int i = 1; i < verts.Length; i++)
        {
            mn = Vector3.Min(mn, verts[i]);
            mx = Vector3.Max(mx, verts[i]);
        }

        Vector3 size = mx - mn;
        if (size.x >= size.y && size.x >= size.z)
            return 0;
        if (size.z >= size.x && size.z >= size.y)
            return 2;
        return 1;
    }

    static float MinOnAxis(Vector3[] verts, int axis)
    {
        float v = Component(verts[0], axis);
        for (int i = 1; i < verts.Length; i++)
            v = Mathf.Min(v, Component(verts[i], axis));
        return v;
    }

    static float MaxOnAxis(Vector3[] verts, int axis)
    {
        float v = Component(verts[0], axis);
        for (int i = 1; i < verts.Length; i++)
            v = Mathf.Max(v, Component(verts[i], axis));
        return v;
    }

    static float EndCrossSection(Vector3[] verts, int axis, float lo, float hi)
    {
        int o1 = axis == 0 ? 1 : 0;
        int o2 = axis == 2 ? 1 : 2;
        if (axis == 1)
            o2 = 2;

        float min1 = float.PositiveInfinity;
        float max1 = float.NegativeInfinity;
        float min2 = float.PositiveInfinity;
        float max2 = float.NegativeInfinity;
        int count = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            float c = Component(verts[i], axis);
            if (c < lo || c > hi)
                continue;
            count++;
            min1 = Mathf.Min(min1, Component(verts[i], o1));
            max1 = Mathf.Max(max1, Component(verts[i], o1));
            min2 = Mathf.Min(min2, Component(verts[i], o2));
            max2 = Mathf.Max(max2, Component(verts[i], o2));
        }

        if (count < 5)
            return 0f;
        return (max1 - min1) * (max2 - min2);
    }

    static Vector3 AxisPoint(int axis, float coord, Vector3[] verts)
    {
        float cy = 0f;
        float cz = 0f;
        int n = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            if (Mathf.Abs(Component(verts[i], axis) - coord) > 1e-3f)
                continue;
            if (axis != 0)
                cy += verts[i].x;
            else
                cy += verts[i].y;
            if (axis != 2)
                cz += verts[i].z;
            else
                cz += verts[i].y;
            n++;
        }

        if (n == 0)
        {
            for (int i = 0; i < verts.Length; i++)
            {
                cy += axis == 0 ? verts[i].y : axis == 1 ? verts[i].x : verts[i].x;
                cz += axis == 2 ? verts[i].y : verts[i].z;
            }

            n = verts.Length;
        }

        cy /= n;
        cz /= n;
        if (axis == 0)
            return new Vector3(coord, cy, cz);
        if (axis == 1)
            return new Vector3(cy, coord, cz);
        return new Vector3(cy, cz, coord);
    }

    static float Component(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;
}