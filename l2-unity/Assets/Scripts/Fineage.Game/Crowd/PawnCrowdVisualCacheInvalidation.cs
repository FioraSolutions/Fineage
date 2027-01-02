using System;
using UnityEngine;

/// <summary>
/// Fineage.Game mesh paths notify crowd visual caches when gear/hierarchy changes; binding lives in gameplay (Assembly-CSharp).
/// </summary>
public static class PawnCrowdVisualCacheInvalidation
{
    static Action<Transform> _invalidateHierarchy;

    public static void Bind(Action<Transform> invalidateHierarchy) =>
        _invalidateHierarchy = invalidateHierarchy;

    public static void Clear() => _invalidateHierarchy = null;

    public static void NotifyHierarchyChanged(Transform hierarchyNode)
    {
        if (hierarchyNode == null)
            return;
        _invalidateHierarchy?.Invoke(hierarchyNode);
    }
}