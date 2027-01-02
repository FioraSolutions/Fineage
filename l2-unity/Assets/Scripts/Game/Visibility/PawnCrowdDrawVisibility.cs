using UnityEngine;

/// <summary>
/// Single owner for pawn mesh draw overrides applied by <see cref="VisibilityManager"/> (forceRenderingOff).
/// Pool checkout does not touch these flags — release happens on roster unregister (#2518).
/// </summary>
public static class PawnCrowdDrawVisibility
{
    public static bool IsExcludedFromCrowdDraw(Renderer renderer)
    {
        if (renderer == null)
            return false;
        return renderer.GetComponentInParent<EntityPickVolumeRoot>(true) != null;
    }

    /// <summary>
    /// Clears crowd cull flags when a pawn leaves the visibility roster (despawn / pool return).
    /// </summary>
    public static void ReleaseCrowdDrawOverrides(Transform root)
    {
        if (root == null)
            return;

        if (root.TryGetComponent(out PawnCrowdTierVisualCache cache))
        {
            cache.ReleaseForRosterRemoval();
            return;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || IsExcludedFromCrowdDraw(r))
                continue;
            if (r.forceRenderingOff)
                r.forceRenderingOff = false;
        }
    }

    public static void ApplyCulledDraw(Transform root, bool hide)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
        ApplyCulledDrawToRenderers(renderers, hide);
    }

    public static void ApplyCulledDrawToRenderers(Renderer[] renderers, bool hide)
    {
        if (renderers == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || IsExcludedFromCrowdDraw(r))
                continue;
            if (r.forceRenderingOff != hide)
                r.forceRenderingOff = hide;
        }
    }
}