using UnityEngine;

/// <summary>
/// Shared LineageWeapons <c>Sword_Tip</c> / <c>Sword_Base</c> placement for prefab bake (Refs #3021).
/// Baked span must match imported mesh geometry within <see cref="SpanRelativeTolerance"/> — not a
/// runtime blade heuristic.
/// </summary>
public static class WeaponSwordMarkerBake
{
    /// <summary>Max |baked − reference| / reference when comparing socket vs mesh-geometry span.</summary>
    public const float SpanRelativeTolerance = 0.01f;

    public const string SwordTipName = "Sword_Tip";
    public const string SwordBaseName = "Sword_Base";

    public static Vector3 MarkerToMeshLocal(Transform marker, Transform meshXf)
    {
        if (marker == null || meshXf == null)
        {
            return Vector3.zero;
        }

        if (marker.parent == meshXf)
        {
            return marker.localPosition;
        }

        return meshXf.InverseTransformPoint(marker.position);
    }

    public static bool TryDominantAxisBoundsLocal(
        Bounds meshBounds,
        out Vector3 minLocal,
        out Vector3 maxLocal,
        out float span)
    {
        minLocal = default;
        maxLocal = default;
        span = 0f;

        Vector3 size = meshBounds.size;
        if (size.sqrMagnitude < 1e-12f)
        {
            return false;
        }

        if (size.x >= size.y && size.x >= size.z)
        {
            minLocal = new Vector3(meshBounds.min.x, meshBounds.center.y, meshBounds.center.z);
            maxLocal = new Vector3(meshBounds.max.x, meshBounds.center.y, meshBounds.center.z);
        }
        else if (size.z >= size.x && size.z >= size.y)
        {
            minLocal = new Vector3(meshBounds.center.x, meshBounds.center.y, meshBounds.min.z);
            maxLocal = new Vector3(meshBounds.center.x, meshBounds.center.y, meshBounds.max.z);
        }
        else
        {
            minLocal = new Vector3(meshBounds.center.x, meshBounds.min.y, meshBounds.center.z);
            maxLocal = new Vector3(meshBounds.center.x, meshBounds.max.y, meshBounds.center.z);
        }

        span = Vector3.Distance(minLocal, maxLocal);
        return span > 1e-6f;
    }

    /// <summary>
    /// Resolves tip/base locals on the flat weapon prefab root (mesh-filter local space).
    /// When imported FBX sockets disagree with mesh geometry by more than 1%, mesh bounds win
    /// (vertex span matches retail FBX length; Unity socket import can be ~100× too short).
    /// </summary>
    public static bool TryResolveMarkerLocalsOnMeshRoot(
        Transform srcRoot,
        Transform srcMeshXf,
        Mesh mesh,
        out Vector3 tipLocal,
        out Vector3 baseLocal,
        out float referenceSpan)
    {
        tipLocal = default;
        baseLocal = default;
        referenceSpan = 0f;
        if (srcMeshXf == null || mesh == null)
        {
            return false;
        }

        if (!TryDominantAxisBoundsLocal(mesh.bounds, out Vector3 boundsMin, out Vector3 boundsMax, out float boundsSpan))
        {
            return false;
        }

        Transform tipSocket = FindNamed(srcRoot, SwordTipName);
        Transform baseSocket = FindNamed(srcRoot, SwordBaseName);
        bool haveSockets = tipSocket != null && baseSocket != null;
        if (haveSockets)
        {
            Vector3 tipMeshLocal = MarkerToMeshLocal(tipSocket, srcMeshXf);
            Vector3 baseMeshLocal = MarkerToMeshLocal(baseSocket, srcMeshXf);
            float socketSpan = Vector3.Distance(tipMeshLocal, baseMeshLocal);
            float relErr = Mathf.Abs(socketSpan - boundsSpan) / Mathf.Max(boundsSpan, 1e-6f);
            Vector3 tipInRoot = srcRoot.InverseTransformPoint(tipSocket.position);
            Vector3 baseInRoot = srcRoot.InverseTransformPoint(baseSocket.position);
            bool oppose = WeaponBladeGeometry.TryComputeBladeEndsInRoot(srcRoot, out WeaponBladeGeometry.BladeEnds geom)
                && WeaponBladeGeometry.MarkersOpposeGeometry(tipInRoot, baseInRoot, geom);
            if (relErr <= SpanRelativeTolerance && socketSpan > 1e-6f
                && (!geom.TipFromTaper || !oppose))
            {
                tipLocal = tipMeshLocal;
                baseLocal = baseMeshLocal;
                referenceSpan = socketSpan;
                return true;
            }
        }

        if (WeaponBladeGeometry.TryComputeBladeEndsInRoot(srcRoot, out WeaponBladeGeometry.BladeEnds ends))
        {
            tipLocal = meshXf.InverseTransformPoint(srcRoot.TransformPoint(ends.TipInRoot));
            baseLocal = meshXf.InverseTransformPoint(srcRoot.TransformPoint(ends.BaseInRoot));
            referenceSpan = ends.SpanMeters;
            return true;
        }

        tipLocal = boundsMin;
        baseLocal = boundsMax;
        referenceSpan = boundsSpan;
        return true;
    }

    public static bool ValidateBakedSpan(float referenceSpan, float bakedSpan, out string error)
    {
        error = null;
        if (referenceSpan < 1e-6f)
        {
            error = "reference span is zero";
            return false;
        }

        float rel = Mathf.Abs(bakedSpan - referenceSpan) / referenceSpan;
        if (rel > SpanRelativeTolerance)
        {
            error =
                "baked marker span " + bakedSpan.ToString("F6") + "m differs from reference " +
                referenceSpan.ToString("F6") + "m by " + (rel * 100f).ToString("F2") +
                "% (max " + (SpanRelativeTolerance * 100f).ToString("F1") + "%)";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Runtime drop/visual blade length: <c>Sword_Tip</c>/<c>Sword_Base</c> world span when it matches
    /// <see cref="LongestMeshWorldAxis"/> within <see cref="SpanRelativeTolerance"/>; otherwise mesh axis (Refs #2011).
    /// </summary>
    public static bool TryResolveBladeWorldSpan(GameObject visual, out float span, out string source)
    {
        span = 0f;
        source = "none";
        if (visual == null)
        {
            return false;
        }

        float meshAxis = LongestMeshWorldAxis(visual);
        Transform root = visual.transform;
        Transform tip = FindNamed(root, SwordTipName);
        Transform bladeBase = FindNamed(root, SwordBaseName);
        if (tip != null && bladeBase != null && tip != bladeBase)
        {
            float markerSpan = Vector3.Distance(bladeBase.position, tip.position);
            if (meshAxis > 1e-6f)
            {
                float relErr = Mathf.Abs(markerSpan - meshAxis) / meshAxis;
                if (relErr <= SpanRelativeTolerance && markerSpan > 1e-6f)
                {
                    span = markerSpan;
                    source = SwordBaseName + "->" + SwordTipName;
                    return true;
                }

                if (markerSpan > 1e-6f)
                {
                    Debug.LogError(
                        "[WeaponSwordMarkerBake] " + SwordBaseName + "/" + SwordTipName +
                        " span " + markerSpan.ToString("F4") + "m disagrees with mesh longest axis " +
                        meshAxis.ToString("F4") + "m by " + (relErr * 100f).ToString("F1") +
                        "% (max " + (SpanRelativeTolerance * 100f).ToString("F1") +
                        "%) on '" + visual.name + "'; using mesh axis for drop scale.");
                }
            }
            else if (markerSpan > 1e-6f)
            {
                span = markerSpan;
                source = SwordBaseName + "->" + SwordTipName;
                return true;
            }
        }

        if (meshAxis > 1e-6f)
        {
            span = meshAxis;
            source = "meshAxis";
            return true;
        }

        return false;
    }

    public static float LongestMeshWorldAxis(GameObject go)
    {
        if (go == null)
        {
            return 0f;
        }

        float longest = 0f;
        MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null)
            {
                continue;
            }

            Vector3 size = Vector3.Scale(mesh.bounds.size, filters[i].transform.lossyScale);
            longest = Mathf.Max(longest, size.x, size.y, size.z);
        }

        SkinnedMeshRenderer[] skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            Mesh mesh = skins[i].sharedMesh;
            if (mesh == null)
            {
                continue;
            }

            Vector3 size = Vector3.Scale(mesh.bounds.size, skins[i].transform.lossyScale);
            longest = Mathf.Max(longest, size.x, size.y, size.z);
        }

        return longest;
    }

    public static bool TryComputeBladeAlongInRoot(Transform weaponRoot, out Vector3 alongInRoot) =>
        WeaponHeroEffect.TryComputeBladeAlongInRoot(weaponRoot, out alongInRoot);

    public static Transform FindNamed(Transform root, string name)
    {
        if (root == null)
        {
            return null;
        }

        if (root.name == name)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindNamed(root.GetChild(i), name);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}