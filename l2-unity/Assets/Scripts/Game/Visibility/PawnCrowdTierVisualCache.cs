using UnityEngine;

/// <summary>
/// Per-pawn cached renderers and tier-dirty crowd visual apply for <see cref="VisibilityManager"/> (#2974 / #3066).
/// </summary>
public sealed class PawnCrowdTierVisualCache : MonoBehaviour
{
    Animator[] _animators;
    SkinnedMeshRenderer[] _skinnedRenderers;
    Renderer[] _crowdDrawRenderers;

    bool _hierarchyInvalid;
    bool _hasApplied;
    CrowdDetailTier _appliedTier;
    bool _appliedKeepAnimatorActive;
    bool _appliedCulledHide;

    public int CacheGeneration { get; private set; }

    public static PawnCrowdTierVisualCache GetOrCreate(Transform pawnRoot)
    {
        if (pawnRoot == null)
            return null;
        if (!pawnRoot.TryGetComponent(out PawnCrowdTierVisualCache cache))
            cache = pawnRoot.gameObject.AddComponent<PawnCrowdTierVisualCache>();
        return cache;
    }

    /// <summary>Notify from gear/mesh rebuild paths in Fineage.Game via <see cref="PawnCrowdVisualCacheInvalidation"/>.</summary>
    public static void NotifyHierarchyChanged(Transform hierarchyNode)
    {
        if (hierarchyNode == null)
            return;
        Entity entity = hierarchyNode.GetComponentInParent<Entity>(true);
        Transform pawnRoot = entity != null ? entity.transform : hierarchyNode;
        if (!pawnRoot.TryGetComponent(out PawnCrowdTierVisualCache cache))
            return;
        cache.InvalidateHierarchy();
    }

    public void InvalidateHierarchy() => _hierarchyInvalid = true;

    /// <summary>After visibility roster unregister or pool return — clears draw overrides and tier apply state.</summary>
    public void ReleaseForRosterRemoval()
    {
        if (_crowdDrawRenderers != null && !AnyStale(_crowdDrawRenderers))
            PawnCrowdDrawVisibility.ApplyCulledDrawToRenderers(_crowdDrawRenderers, hide: false);
        else
            PawnCrowdDrawVisibility.ApplyCulledDraw(transform, hide: false);

        _hierarchyInvalid = true;
        _hasApplied = false;
        _animators = null;
        _skinnedRenderers = null;
        _crowdDrawRenderers = null;
    }

    public void ApplyIfDirty(CrowdDetailTier tier, CrowdLodProfile profile, bool keepAnimatorActive)
    {
        if (profile == null)
            return;

        bool culledHide = tier == CrowdDetailTier.TCulled;
        bool applyNeeded = _hierarchyInvalid
            || !_hasApplied
            || _appliedTier != tier
            || _appliedKeepAnimatorActive != keepAnimatorActive
            || _appliedCulledHide != culledHide;

        RefreshCacheIfNeeded();
        if (!applyNeeded && !NeedsRebuild())
            return;

        _hierarchyInvalid = false;
        CrowdTierVisualPolicy.ApplyToCachedRenderers(
            _animators,
            _skinnedRenderers,
            transform,
            tier,
            profile,
            keepAnimatorActive);
        PawnCrowdDrawVisibility.ApplyCulledDrawToRenderers(_crowdDrawRenderers, culledHide);

        _hasApplied = true;
        _appliedTier = tier;
        _appliedKeepAnimatorActive = keepAnimatorActive;
        _appliedCulledHide = culledHide;
    }

    void RefreshCacheIfNeeded()
    {
        if (!NeedsRebuild())
            return;

        _animators = GetComponentsInChildren<Animator>(false);
        _skinnedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(false);

        Renderer[] allRenderers = GetComponentsInChildren<Renderer>(false);
        int count = 0;
        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r != null && !PawnCrowdDrawVisibility.IsExcludedFromCrowdDraw(r))
                count++;
        }

        if (count == 0)
            _crowdDrawRenderers = System.Array.Empty<Renderer>();
        else
        {
            var crowd = new Renderer[count];
            int w = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer r = allRenderers[i];
                if (r == null || PawnCrowdDrawVisibility.IsExcludedFromCrowdDraw(r))
                    continue;
                crowd[w++] = r;
            }

            _crowdDrawRenderers = crowd;
        }

        CacheGeneration++;
    }

    bool NeedsRebuild()
    {
        if (_animators == null || _skinnedRenderers == null || _crowdDrawRenderers == null)
            return true;
        if (_hierarchyInvalid)
            return true;
        return AnyStale(_animators) || AnyStale(_skinnedRenderers) || AnyStale(_crowdDrawRenderers);
    }

    static bool AnyStale(Object[] items)
    {
        if (items == null)
            return true;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null)
                return true;
        }

        return false;
    }

    void OnDestroy()
    {
        _animators = null;
        _skinnedRenderers = null;
        _crowdDrawRenderers = null;
    }
}