using UnityEngine;

/// <summary>
/// After walk-mesh snap places the pawn root at the floor, align the visible mesh to that root.
/// Humanoids: retail imports should put the sole on the root; when the lowest foot bone sits
/// below the root, lift the root so the sole matches the walk deck. Structure NPCs (no foot bones):
/// lift so the lowest renderer bounds sit on the root plane, matching FallbackCreate.FitVisualHeight.
/// </summary>
public static class NpcSpawnVisualGrounding
{
    const float MaxCorrectionMeters = 3f;

    public static bool TryApply(GameObject go, out float liftMeters)
    {
        liftMeters = 0f;
        if (go == null)
            return false;

        if (PawnPlacement.TryMeasureFootClearance(go.transform, out float footClearance))
            return TryLiftForClearance(go, footClearance, "foot bone", out liftMeters);

        if (TryMeasureRendererBottomClearance(go.transform, out float bottomClearance))
            return TryLiftForClearance(go, bottomClearance, "renderer bounds", out liftMeters);

        return false;
    }

    static bool TryLiftForClearance(GameObject go, float clearance, string source, out float liftMeters)
    {
        liftMeters = 0f;
        if (clearance >= PawnFeetProfile.MinFootBoneClearanceMeters)
            return false;

        liftMeters = -clearance;
        if (liftMeters > MaxCorrectionMeters)
        {
            Debug.LogError(
                "[NpcSpawnVisualGrounding] npc root '"
                + go.name
                + "' "
                + source
                + " clearance="
                + clearance.ToString("F3")
                + " m needs lift "
                + liftMeters.ToString("F3")
                + " m (> "
                + MaxCorrectionMeters.ToString("F1")
                + " m cap); mesh pivot or import is wrong");
            return false;
        }

        if (liftMeters <= 0.0005f)
            return false;

        go.transform.position += Vector3.up * liftMeters;
        return true;
    }

    /// <summary>Lowest enabled renderer bottom relative to the pawn root (negative = mesh hangs below the root).</summary>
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
            if (r == null || !r.enabled)
                continue;
            if (L2ActorMeshPolicy.IsSkeletonPlaceholder(r.name)
                || (r is SkinnedMeshRenderer smr && L2ActorMeshPolicy.IsAlphaOverlayRenderer(smr)))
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
}