using System;
using UnityEngine;

/// <summary>
/// After walk-mesh snap places the pawn root at the floor, align the visible rig to that root by offsetting visual
/// children — never the authoritative pawn root / server position. Humanoids: lowest foot bone on the root plane.
/// Structure NPCs: lowest body mesh on the root plane (FallbackCreate.FitVisualHeight pattern).
/// </summary>
public static class NpcSpawnVisualGrounding
{
    const float LargeOffsetLogThresholdMeters = 2f;

    public static bool TryApply(GameObject go, out float offsetMeters)
    {
        offsetMeters = 0f;
        if (go == null)
            return false;

        RestoreVisualBaselines(go.transform);

        if (!TryComputeRequiredLocalOffset(go.transform, out float localYOffset))
            return false;

        if (localYOffset > LargeOffsetLogThresholdMeters)
        {
            Debug.LogError(
                "[NpcSpawnVisualGrounding] npc root '"
                + go.name
                + "' needs visual offset "
                + localYOffset.ToString("F3")
                + " m; mesh pivot or import is wrong");
        }

        ApplyVisualLocalOffset(go.transform, localYOffset);
        offsetMeters = localYOffset;
        return true;
    }

    static bool TryComputeRequiredLocalOffset(Transform root, out float localYOffset)
    {
        localYOffset = 0f;
        if (PawnPlacement.TryMeasureFootClearance(root, out float footClearance))
            return TryOffsetForClearance(footClearance, out localYOffset);

        if (TryMeasureRendererBottomClearance(root, out float bottomClearance))
            return TryOffsetForClearance(bottomClearance, out localYOffset);

        return false;
    }

    static bool TryOffsetForClearance(float clearance, out float localYOffset)
    {
        localYOffset = 0f;
        if (clearance >= PawnFeetProfile.MinFootBoneClearanceMeters)
            return false;

        localYOffset = -clearance;
        return localYOffset > 0.0005f;
    }

    static void RestoreVisualBaselines(Transform root)
    {
        NpcVisualGroundOffsetBaseline[] baselines =
            root.GetComponentsInChildren<NpcVisualGroundOffsetBaseline>(true);
        for (int i = 0; i < baselines.Length; i++)
            baselines[i].Restore();
    }

    static void ApplyVisualLocalOffset(Transform root, float localYOffset)
    {
        Transform rig = ResolveVisualRigTransform(root);
        if (rig == root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (IsClickAreaTransform(child))
                    continue;
                GetOrAddBaseline(child).ApplyOffset(localYOffset);
            }
        }
        else
        {
            GetOrAddBaseline(rig).ApplyOffset(localYOffset);
        }
    }

    static NpcVisualGroundOffsetBaseline GetOrAddBaseline(Transform rig)
    {
        NpcVisualGroundOffsetBaseline baseline = rig.GetComponent<NpcVisualGroundOffsetBaseline>();
        if (baseline == null)
            baseline = rig.gameObject.AddComponent<NpcVisualGroundOffsetBaseline>();
        return baseline;
    }

    static Transform ResolveVisualRigTransform(Transform pawnRoot)
    {
        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        if (animator != null && animator.transform != pawnRoot)
            return animator.transform;

        for (int i = 0; i < pawnRoot.childCount; i++)
        {
            Transform child = pawnRoot.GetChild(i);
            if (!IsClickAreaTransform(child))
                return child;
        }

        return pawnRoot;
    }

    static bool IsClickAreaTransform(Transform t)
    {
        return t != null
            && t.name.IndexOf("click_area", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsExcludedRenderer(Renderer r)
    {
        if (r == null || !r.enabled)
            return true;
        if (L2ActorMeshPolicy.IsSkeletonPlaceholder(r.name))
            return true;
        if (r is SkinnedMeshRenderer smr && L2ActorMeshPolicy.IsAlphaOverlayRenderer(smr))
            return true;
        if (IsUnderClickArea(r.transform))
            return true;
        return false;
    }

    static bool IsUnderClickArea(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            if (IsClickAreaTransform(p))
                return true;
        }

        return false;
    }

    /// <summary>Lowest enabled body renderer bottom relative to the pawn root (negative = mesh hangs below the root).</summary>
    public static bool TryMeasureRendererBottomClearance(Transform root, out float clearance)
    {
        clearance = 0f;
        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return false;

        float rootY = root.position.y;
        float lowestBottom = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (IsExcludedRenderer(r))
                continue;

            float bottom = r.bounds.min.y;
            if (!found || bottom < lowestBottom)
            {
                lowestBottom = bottom;
                found = true;
            }
        }

        if (!found)
            return false;
        clearance = lowestBottom - rootY;
        return true;
    }

    /// <summary>Persists prefab-local rig position so pooled NPCs restore before each spawn offset.</summary>
    sealed class NpcVisualGroundOffsetBaseline : MonoBehaviour
    {
        Vector3 _baselineLocalPosition;
        bool _captured;

        public void Restore()
        {
            if (!_captured)
                return;
            transform.localPosition = _baselineLocalPosition;
        }

        public void ApplyOffset(float localYOffset)
        {
            if (!_captured)
            {
                _baselineLocalPosition = transform.localPosition;
                _captured = true;
            }

            transform.localPosition = _baselineLocalPosition + new Vector3(0f, localYOffset, 0f);
        }
    }
}