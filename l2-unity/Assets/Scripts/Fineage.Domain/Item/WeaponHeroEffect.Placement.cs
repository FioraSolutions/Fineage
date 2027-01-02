using System.Collections.Generic;
using UnityEngine;

public static partial class WeaponHeroEffect
{
    /// <summary>Matches <c>WeaponSwordMarkerBake.SpanRelativeTolerance</c> (#3021).</summary>
    public const float MarkerSpanRelativeTolerance = 0.01f;

    static readonly HashSet<int> StaleMarkerLoggedRoots = new HashSet<int>();
    /// <summary>
    /// Interlude weapongrp <c>junk1A</c>/<c>junk1B</c> hero effect attachment in UE weapon space
    /// (X = along blade, Y = width, Z = thickness), same axis convention as enchant <c>junk2A</c> offsets.
    /// </summary>
    public static void ComputeAnchorLocalPose(
        WeaponHeroAttach attach,
        Vector3 lengthAxis,
        Vector3 widthAxis,
        Vector3 thicknessAxis,
        out Vector3 localPosition,
        out Quaternion localRotation,
        out Vector3 localScale)
    {
        lengthAxis = lengthAxis.sqrMagnitude > 1e-10f ? lengthAxis.normalized : Vector3.right;
        widthAxis = widthAxis.sqrMagnitude > 1e-10f ? widthAxis.normalized : Vector3.up;
        thicknessAxis = thicknessAxis.sqrMagnitude > 1e-10f ? thicknessAxis.normalized : Vector3.forward;

        localRotation = Quaternion.FromToRotation(Vector3.right, lengthAxis);
        localPosition = MapUeWeaponOffsetToLocal(
            attach.OffsetX,
            attach.OffsetY,
            attach.OffsetZ,
            lengthAxis,
            widthAxis,
            thicknessAxis);

        float sx = attach.ScaleX != 0f ? attach.ScaleX : 1f;
        float sy = attach.ScaleY != 0f ? attach.ScaleY : 1f;
        localScale = new Vector3(sx, sy, sy);
    }

    public static bool TryComputeAnchorLocalPose(
        WeaponHeroAttach attach,
        Transform weaponRoot,
        out Vector3 localPosition,
        out Quaternion localRotation,
        out Vector3 localScale)
    {
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        localScale = Vector3.one;

        if (weaponRoot == null)
            return false;

        if (!TryGetWeaponBladeAxes(
                weaponRoot,
                out Vector3 lengthAxis,
                out Vector3 widthAxis,
                out Vector3 thicknessAxis))
        {
            localPosition = new Vector3(
                attach.OffsetX * UuToMeters,
                attach.OffsetY * UuToMeters,
                attach.OffsetZ * UuToMeters);
            float sx = attach.ScaleX != 0f ? attach.ScaleX : 1f;
            float sy = attach.ScaleY != 0f ? attach.ScaleY : 1f;
            localScale = new Vector3(sx, sy, sy);
            return false;
        }

        ComputeAnchorLocalPose(
            attach,
            lengthAxis,
            widthAxis,
            thicknessAxis,
            out localPosition,
            out localRotation,
            out localScale);
        return true;
    }

    /// <summary>
    /// Blade axis in weapon-root local space pointing from grip/hilt toward the blade tip (+X length, +Y width, +Z thickness).
    /// Prefers Sword_Base -> Sword_Tip markers when span matches mesh (retail socket vector). Stale markers fall
    /// back to dominant mesh bounds oriented by <see cref="WeaponBladeAxisCatalog"/> retail FBX Sword_Tip→Base.
    /// </summary>
    public static bool TryGetWeaponBladeAxes(Transform weaponRoot, out Vector3 lengthAxis, out Vector3 widthAxis, out Vector3 thicknessAxis)
    {
        lengthAxis = Vector3.right;
        widthAxis = Vector3.up;
        thicknessAxis = Vector3.forward;
        if (weaponRoot == null)
            return false;

        Vector3 along = Vector3.zero;
        Transform tipMarker = FindChildRecursive(weaponRoot, "Sword_Tip");
        Transform baseMarker = FindChildRecursive(weaponRoot, "Sword_Base");
        if (tipMarker != null && baseMarker != null)
        {
            Vector3 baseInRoot = weaponRoot.InverseTransformPoint(baseMarker.position);
            Vector3 tipInRoot = weaponRoot.InverseTransformPoint(tipMarker.position);
            along = tipInRoot - baseInRoot;
            float markerSpan = along.magnitude;
            if (TryGetDominantMeshSpanInRoot(weaponRoot, out float meshSpan))
            {
                float relErr = Mathf.Abs(markerSpan - meshSpan) / Mathf.Max(meshSpan, 1e-6f);
                bool markersTrustworthy = markerSpan > 1e-6f
                    && meshSpan > 1e-6f
                    && relErr <= MarkerSpanRelativeTolerance;
                if (!markersTrustworthy && meshSpan > 1e-6f)
                {
                    LogStaleMarkersOnce(weaponRoot, markerSpan, meshSpan, relErr);
                    along = Vector3.zero;
                }
            }
        }

        if (along.sqrMagnitude < 1e-10f)
        {
            if (!TryComputeAlongFromMeshDominantAxis(weaponRoot, out along))
                return false;
        }

        if (along.sqrMagnitude < 1e-10f)
            return false;

        lengthAxis = along.normalized;
        Vector3 refUp = Mathf.Abs(Vector3.Dot(lengthAxis, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
        thicknessAxis = Vector3.Cross(lengthAxis, refUp).normalized;
        widthAxis = Vector3.Cross(thicknessAxis, lengthAxis).normalized;
        return true;
    }

    static bool TryGetDominantMeshSpanInRoot(Transform weaponRoot, out float span)
    {
        span = 0f;
        if (!TryGetWeaponMeshBounds(weaponRoot, out Transform meshXf, out Bounds localBounds))
            return false;
        if (!TryBladeMinMaxLocal(localBounds, out Vector3 minLocal, out Vector3 maxLocal))
            return false;

        Vector3 endA = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(minLocal));
        Vector3 endB = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(maxLocal));
        span = Vector3.Distance(endA, endB);
        return span > 1e-6f;
    }

    static bool TryComputeAlongFromMeshDominantAxis(Transform weaponRoot, out Vector3 along) =>
        TryComputeBladeAlongInRoot(weaponRoot, out along);

    /// <summary>
    /// Blade direction in weapon-root local space when committed markers are stale: dominant mesh
    /// bounds oriented to retail FBX Sword_Tip→Sword_Base from <see cref="WeaponBladeAxisCatalog"/>.
    /// </summary>
    public static bool TryComputeBladeAlongInRoot(Transform weaponRoot, out Vector3 alongInRoot)
    {
        alongInRoot = Vector3.zero;
        if (weaponRoot == null)
            return false;

        if (!TryGetWeaponMeshBounds(weaponRoot, out Transform meshXf, out Bounds localBounds))
            return false;
        if (!TryBladeMinMaxLocal(localBounds, out Vector3 minLocal, out Vector3 maxLocal))
            return false;

        Vector3 minInRoot = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(minLocal));
        Vector3 maxInRoot = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(maxLocal));
        WeaponBladeAxisCatalog.TryGetForWeaponRoot(weaponRoot, out WeaponBladeAxisCatalog.Entry entry);
        alongInRoot = WeaponBladeAxisCatalog.OrientBoundsAlongToRetail(minInRoot, maxInRoot, entry);
        return alongInRoot.sqrMagnitude >= 1e-10f;
    }

    /// <summary>
    /// Root-local Sword_Tip / Sword_Base positions for prefab bake: retail sockets when span matches mesh,
    /// otherwise bound ends oriented like <see cref="TryComputeBladeAlongInRoot"/>.
    /// </summary>
    public static bool TryResolveRetailMarkerLocalsOnRoot(
        Transform weaponRoot,
        out Vector3 tipInRoot,
        out Vector3 baseInRoot,
        out float referenceSpan)
    {
        tipInRoot = baseInRoot = Vector3.zero;
        referenceSpan = 0f;
        if (weaponRoot == null)
            return false;

        if (!TryGetWeaponMeshBounds(weaponRoot, out Transform meshXf, out Bounds localBounds))
            return false;

        if (WeaponBladeAxisCatalog.TryGetForWeaponRoot(weaponRoot, out WeaponBladeAxisCatalog.Entry catalog)
            && catalog.SocketSpanMeters > 1e-3f
            && catalog.RetailTip.sqrMagnitude > 1e-8f
            && catalog.RetailBase.sqrMagnitude > 1e-8f)
        {
            tipInRoot = catalog.RetailTip;
            baseInRoot = catalog.RetailBase;
            referenceSpan = catalog.SocketSpanMeters;
            return true;
        }

        if (!TryBladeMinMaxLocal(localBounds, out Vector3 minLocal, out Vector3 maxLocal))
            return false;

        Vector3 minInRoot = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(minLocal));
        Vector3 maxInRoot = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(maxLocal));
        WeaponBladeAxisCatalog.TryGetForWeaponRoot(weaponRoot, out WeaponBladeAxisCatalog.Entry entry);
        Vector3 along = WeaponBladeAxisCatalog.OrientBoundsAlongToRetail(minInRoot, maxInRoot, entry);
        if (along.sqrMagnitude < 1e-10f)
            return false;

        // along points tip→base; retail marker vector is tip minus base.
        if (Vector3.Dot(along.normalized, (minInRoot - maxInRoot).normalized) >= 0f)
        {
            tipInRoot = minInRoot;
            baseInRoot = maxInRoot;
        }
        else
        {
            tipInRoot = maxInRoot;
            baseInRoot = minInRoot;
        }

        referenceSpan = Vector3.Distance(tipInRoot, baseInRoot);
        return referenceSpan > 1e-6f;
    }

    static void LogStaleMarkersOnce(Transform weaponRoot, float markerSpan, float meshSpan, float relErrPercent)
    {
        if (weaponRoot == null)
            return;

        int key = weaponRoot.GetInstanceID();
        lock (StaleMarkerLoggedRoots)
        {
            if (!StaleMarkerLoggedRoots.Add(key))
                return;
        }

        Debug.LogError(
            "[WeaponHeroEffect] Sword_Base/Sword_Tip span " + markerSpan.ToString("F4") +
            "m disagrees with mesh dominant-axis span " + meshSpan.ToString("F4") + "m by " +
            (relErrPercent * 100f).ToString("F1") + "% (max " +
            (MarkerSpanRelativeTolerance * 100f).ToString("F1") +
            "%) on '" + weaponRoot.name +
            "'; using mesh geometry for hero glow axis (rebake prefab markers per #3021).");
    }

    static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null)
            return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
                return child;
            Transform nested = FindChildRecursive(child, targetName);
            if (nested != null)
                return nested;
        }
        return null;
    }

    /// <summary>
    /// Glow mesh extent and min corner along its length axis (mesh-local, meters).
    /// </summary>
    public static void MeasureGlowMesh(Mesh mesh, out float lengthMeters, out float minAlongLengthMeters)
    {
        lengthMeters = 1f;
        minAlongLengthMeters = 0f;
        if (mesh == null)
            return;

        Bounds b = mesh.bounds;
        if (!TryBladeMinMaxLocal(b, out Vector3 minLocal, out Vector3 maxLocal))
            return;

        int axis = DominantAxis(b.size);
        lengthMeters = Mathf.Max(Component(maxLocal, axis) - Component(minLocal, axis), 1e-6f);
        minAlongLengthMeters = Component(minLocal, axis);
    }

    public static Vector3 MapUeWeaponOffsetToLocal(
        float offsetXUu,
        float offsetYUu,
        float offsetZUu,
        Vector3 lengthAxis,
        Vector3 widthAxis,
        Vector3 thicknessAxis)
    {
        float x = offsetXUu * UuToMeters;
        float y = offsetYUu * UuToMeters;
        float z = offsetZUu * UuToMeters;
        return lengthAxis * x + widthAxis * y + thicknessAxis * z;
    }

    static bool TryGetWeaponMeshBounds(Transform weaponRoot, out Transform meshXf, out Bounds localBounds)
    {
        meshXf = null;
        localBounds = default;
        MeshFilter mf = weaponRoot.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            meshXf = mf.transform;
            localBounds = mf.sharedMesh.bounds;
            return true;
        }

        SkinnedMeshRenderer smr = weaponRoot.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr != null && smr.sharedMesh != null)
        {
            meshXf = smr.transform;
            localBounds = smr.sharedMesh.bounds;
            return true;
        }

        return false;
    }

    static bool TryBladeMinMaxLocal(Bounds bounds, out Vector3 minLocal, out Vector3 maxLocal)
    {
        Vector3 size = bounds.size;
        if (size.sqrMagnitude < 1e-12f)
        {
            minLocal = maxLocal = bounds.center;
            return false;
        }

        if (size.x >= size.y && size.x >= size.z)
        {
            minLocal = new Vector3(bounds.min.x, bounds.center.y, bounds.center.z);
            maxLocal = new Vector3(bounds.max.x, bounds.center.y, bounds.center.z);
            return true;
        }

        if (size.z >= size.x && size.z >= size.y)
        {
            minLocal = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            maxLocal = new Vector3(bounds.center.x, bounds.center.y, bounds.max.z);
            return true;
        }

        minLocal = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        maxLocal = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        return true;
    }

    static int DominantAxis(Vector3 size)
    {
        if (size.x >= size.y && size.x >= size.z)
            return 0;
        if (size.z >= size.x && size.z >= size.y)
            return 2;
        return 1;
    }

    static float Component(Vector3 v, int axis)
    {
        return axis == 0 ? v.x : axis == 1 ? v.y : v.z;
    }
}
