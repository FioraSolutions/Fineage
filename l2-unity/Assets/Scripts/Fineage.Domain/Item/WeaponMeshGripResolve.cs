using UnityEngine;

/// <summary>
/// UE2 weapon root = grip/hilt. When imported mesh vertices are offset from the prefab root,
/// identity attach leaves the hull floating off <c>Sword Bone</c> / <c>Weapon_R_Bone</c> (#3546).
/// Uses the same dominant-axis mesh bounds contract as <see cref="WeaponHeroEffect"/> and
/// <see cref="WeaponSwordMarkerBake"/>.
/// </summary>
public static class WeaponMeshGripResolve
{
    const float MinGripOffsetMeters = 1e-4f;

    /// <summary>
    /// Grip point in weapon-root local space (the bound end closer to the root origin).
    /// </summary>
    public static bool TryGetGripLocalOffset(Transform weaponRoot, out Vector3 gripLocal)
    {
        gripLocal = Vector3.zero;
        if (weaponRoot == null)
            return false;

        if (!TryGetWeaponMeshBounds(weaponRoot, out Transform meshXf, out Bounds localBounds))
            return false;

        if (!TryDominantAxisEnds(localBounds, out Vector3 minLocal, out Vector3 maxLocal))
            return false;

        Vector3 endA = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(minLocal));
        Vector3 endB = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(maxLocal));
        gripLocal = endA.sqrMagnitude <= endB.sqrMagnitude ? endA : endB;
        return gripLocal.sqrMagnitude >= MinGripOffsetMeters * MinGripOffsetMeters;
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

    static bool TryDominantAxisEnds(Bounds bounds, out Vector3 minLocal, out Vector3 maxLocal)
    {
        minLocal = default;
        maxLocal = default;
        Vector3 size = bounds.size;
        if (size.sqrMagnitude < 1e-12f)
            return false;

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
}