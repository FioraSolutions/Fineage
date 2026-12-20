using UnityEngine;

public static partial class EnchantGlow
{
    /// <summary>
    /// Longest mesh-bound axis in weapon-root local space: +X length, +Y width, +Z thickness (UE weapongrp offsets).
    /// </summary>
    public static bool TryGetWeaponBladeAxes(Transform weaponRoot, out Vector3 lengthAxis, out Vector3 widthAxis, out Vector3 thicknessAxis)
    {
        lengthAxis = Vector3.right;
        widthAxis = Vector3.up;
        thicknessAxis = Vector3.forward;
        if (weaponRoot == null)
            return false;

        if (!TryGetWeaponMeshBounds(weaponRoot, out Transform meshXf, out Bounds localBounds))
            return false;

        if (!TryBladeMinMaxLocal(localBounds, out Vector3 minLocal, out Vector3 maxLocal))
            return false;

        Vector3 hiltWorld = meshXf.TransformPoint(minLocal);
        Vector3 tipWorld = meshXf.TransformPoint(maxLocal);
        Vector3 hiltInRoot = weaponRoot.InverseTransformPoint(hiltWorld);
        Vector3 tipInRoot = weaponRoot.InverseTransformPoint(tipWorld);
        Vector3 along = tipInRoot - hiltInRoot;
        if (along.sqrMagnitude < 1e-10f)
            return false;

        lengthAxis = along.normalized;
        Vector3 refUp = Mathf.Abs(Vector3.Dot(lengthAxis, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
        thicknessAxis = Vector3.Cross(lengthAxis, refUp).normalized;
        widthAxis = Vector3.Cross(thicknessAxis, lengthAxis).normalized;
        return true;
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