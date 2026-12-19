using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class L2OverheadAnchor
{
    public static Vector3 GetWorldPos(Transform root)
    {
        if (root == null)
            return Vector3.zero;

        return ResolveWorldPos(root.GetInstanceID(), useEntityCache: false, root, 0f);
    }

    static Vector3 ResolveWorldPos(int cacheKey, bool useEntityCache, Transform root, float collisionHeight)
    {
        if (TryLiveHeadBone(cacheKey, useEntityCache, root, collisionHeight, out Transform head)
            && head != null)
            return head.position + Vector3.up * NameOffsetMeters;

        // Official Interlude: name base is feet + 2×collision height + NameOffset.
        if (collisionHeight > 0.0001f)
            return root.position + Vector3.up * L2NameplateAnchor.HeightFromFeet(collisionHeight, NameOffsetMeters);

        return root.position + Vector3.up * FallbackLocalTopY(root);
    }

    static bool TryLiveHeadBone(
        int cacheKey,
        bool useEntityCache,
        Transform root,
        float collisionHeight,
        out Transform head)
    {
        head = null;
        Dictionary<int, Transform> cache = useEntityCache ? _headBoneByEntity : _headBoneByInstance;
        if (cacheKey != 0 && cache.TryGetValue(cacheKey, out Transform cached))
        {
            if (cached == null)
                cache.Remove(cacheKey);
            else
                head = cached;
        }

        if (head == null)
        {
            if (!L2PawnHeadBoneResolve.TryResolve(root, out head) || head == null)
                return false;
            if (cacheKey != 0)
                cache[cacheKey] = head;
        }

        // Retail name base: feet + 2×collisionHeight + NameOffset. Trust a live head bone only
        // when it sits at or above the capsule top (death poses drop below and fall back to CH).
        if (collisionHeight > 0.0001f)
        {
            float localY = root.InverseTransformPoint(head.position).y;
            if (!L2NameplateAnchor.ShouldTrustHeadBoneForOverhead(localY, collisionHeight))
                return false;
        }

        return true;
    }

    static float CollisionHeightOf(Entity entity)
    {
        if (entity == null || entity.Appearance == null)
            return 0f;
        return entity.Appearance.CollisionHeight;
    }

    static float FallbackLocalTopY(Transform root)
    {
        SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        bool has = false;
        float maxY = 0f;
        for (int i = 0; i < skins.Length; i++)
        {
            if (skins[i] == null)
                continue;
            float y = root.InverseTransformPoint(skins[i].bounds.max).y;
            if (!has || y > maxY)
            {
                maxY = y;
                has = true;
            }
        }

        if (has && maxY > 0.05f)
            return Mathf.Min(maxY, 8f) + NameOffsetMeters;

        return 1.2f + NameOffsetMeters;
    }

}
