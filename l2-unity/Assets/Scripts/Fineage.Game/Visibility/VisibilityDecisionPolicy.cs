using System.Collections.Generic;

/// <summary>Pure visibility decisions for EditMode tests (no Unity scene).</summary>
public static class VisibilityDecisionPolicy
{
    /// <summary>Extra meters beyond pawn draw before a visible pawn is culled for distance (#2938).</summary>
    public const float PawnDrawCullExitMarginMeters = 2.5f;

    /// <summary>Meters inside pawn draw before a distance-culled pawn becomes visible again (#2938).</summary>
    public const float PawnDrawCullEnterMarginMeters = 2.5f;

    /// <summary>Distance band (squared meters) around the character-cap cutoff for sticky membership (#2938).</summary>
    public const float CharacterCapHysteresisMeters = 3f;

    public static float PawnDrawCullExitMarginSq => PawnDrawCullExitMarginMeters * PawnDrawCullExitMarginMeters;

    public static float PawnDrawCullEnterMarginSq => PawnDrawCullEnterMarginMeters * PawnDrawCullEnterMarginMeters;

    public static float CharacterCapHysteresisSq => CharacterCapHysteresisMeters * CharacterCapHysteresisMeters;

    public static CrowdDetailTier TierForDistanceSq(
        float distSq,
        float tier1MaxSq,
        float tier2MaxSq,
        float tier3MaxSq,
        float pawnDrawMaxSq)
    {
        if (distSq > pawnDrawMaxSq)
            return CrowdDetailTier.TCulled;
        if (distSq <= tier1MaxSq)
            return CrowdDetailTier.T1Near;
        if (distSq <= tier2MaxSq)
            return CrowdDetailTier.T2Mid;
        if (distSq <= tier3MaxSq)
            return CrowdDetailTier.T3Far;
        return CrowdDetailTier.TCulled;
    }

    /// <summary>
    /// Applies pawn-draw distance hysteresis so pawns hovering at the clip ring do not toggle every frame.
    /// Uses prior tier and distance cull reason only; cap/frustum culled pawns are not held past draw distance.
    /// </summary>
    public static void ApplyPawnDrawDistanceHysteresis(
        float[] distSq,
        CrowdDetailTier[] tiers,
        CrowdDetailTier[] previousTiers,
        VisibilityCullReason[] previousCullReasons,
        int count,
        float tier1MaxSq,
        float tier2MaxSq,
        float tier3MaxSq,
        float pawnDrawMaxSq)
    {
        if (distSq == null || tiers == null || count <= 0 || pawnDrawMaxSq <= 0f)
            return;

        float exitMaxSq = pawnDrawMaxSq + PawnDrawCullExitMarginSq;
        float enterMaxSq = pawnDrawMaxSq - PawnDrawCullEnterMarginSq;
        if (enterMaxSq < 0f)
            enterMaxSq = 0f;

        for (int i = 0; i < count; i++)
        {
            CrowdDetailTier raw = tiers[i];
            CrowdDetailTier prev = previousTiers != null && i < previousTiers.Length
                ? previousTiers[i]
                : raw;
            VisibilityCullReason prevReason = previousCullReasons != null && i < previousCullReasons.Length
                ? previousCullReasons[i]
                : VisibilityCullReason.None;

            float d = distSq[i];
            bool prevVisible = prev != CrowdDetailTier.TCulled;

            if (prevVisible)
            {
                if (d > pawnDrawMaxSq && d <= exitMaxSq)
                {
                    tiers[i] = TierForDistanceSq(d, tier1MaxSq, tier2MaxSq, tier3MaxSq, float.MaxValue);
                    continue;
                }
            }
            else if (prevReason == VisibilityCullReason.Distance)
            {
                if (d <= pawnDrawMaxSq && d > enterMaxSq)
                {
                    tiers[i] = CrowdDetailTier.TCulled;
                    continue;
                }
            }

            tiers[i] = raw;
        }
    }

    /// <summary>
    /// Enforces RENDERCHARACTERCOUNT: keep nearest spawned pawns, cull the rest.
    /// Sorts by squared distance then <paramref name="entityIds"/> for stable cap boundaries (#2938).
    /// </summary>
    public static void ApplyRenderCharacterCap(
        int[] entityIds,
        float[] distSq,
        CrowdDetailTier[] tiers,
        int count,
        int maxCharacters,
        int localPlayerIndex)
    {
        ApplyRenderCharacterCap(entityIds, distSq, tiers, previousTiers: null, count, maxCharacters, localPlayerIndex);
    }

    /// <summary>
    /// Cap enforcement with optional hysteresis from the previous frame's tiers.
    /// </summary>
    public static void ApplyRenderCharacterCap(
        int[] entityIds,
        float[] distSq,
        CrowdDetailTier[] tiers,
        CrowdDetailTier[] previousTiers,
        int count,
        int maxCharacters,
        int localPlayerIndex)
    {
        if (maxCharacters <= 0 || entityIds == null || count <= 0)
            return;

        var scratch = new List<(int index, float d)>(count);
        for (int i = 0; i < count; i++)
        {
            if (i == localPlayerIndex)
                continue;
            if (tiers[i] == CrowdDetailTier.TCulled)
                continue;
            scratch.Add((i, distSq[i]));
        }

        if (scratch.Count <= maxCharacters)
            return;

        scratch.Sort((a, b) => CompareDistanceThenEntityId(a.index, b.index, distSq, entityIds));

        float cutoffDistSq = scratch[maxCharacters - 1].d;
        float stickyMaxSq = cutoffDistSq + CharacterCapHysteresisSq;

        for (int k = maxCharacters; k < scratch.Count; k++)
        {
            int index = scratch[k].index;
            if (!IsCapBoundarySticky(index, distSq, stickyMaxSq, previousTiers))
                tiers[index] = CrowdDetailTier.TCulled;
        }

        int visible = CountNonCulledCapEligible(tiers, count, localPlayerIndex);
        if (visible <= maxCharacters)
            return;

        var overflow = new List<int>(visible - maxCharacters);
        for (int i = 0; i < count; i++)
        {
            if (i == localPlayerIndex)
                continue;
            if (tiers[i] != CrowdDetailTier.TCulled)
                overflow.Add(i);
        }

        int toCull = visible - maxCharacters;
        CullNonStickyOverflow(overflow, toCull, distSq, entityIds, tiers, stickyMaxSq, previousTiers);
    }

    static bool IsCapBoundarySticky(
        int index,
        float[] distSq,
        float stickyMaxSq,
        CrowdDetailTier[] previousTiers)
    {
        return previousTiers != null
               && index < previousTiers.Length
               && previousTiers[index] != CrowdDetailTier.TCulled
               && distSq[index] <= stickyMaxSq;
    }

    /// <summary>Only non-sticky overflow is culled; sticky pawns may exceed the cap briefly (#2938).</summary>
    static void CullNonStickyOverflow(
        List<int> overflow,
        int toCull,
        float[] distSq,
        int[] entityIds,
        CrowdDetailTier[] tiers,
        float stickyMaxSq,
        CrowdDetailTier[] previousTiers)
    {
        int culled = 0;
        overflow.Sort((a, b) => CompareDistanceThenEntityId(b, a, distSq, entityIds));
        for (int i = 0; i < overflow.Count && culled < toCull; i++)
        {
            int index = overflow[i];
            if (tiers[index] == CrowdDetailTier.TCulled)
                continue;
            if (IsCapBoundarySticky(index, distSq, stickyMaxSq, previousTiers))
                continue;
            tiers[index] = CrowdDetailTier.TCulled;
            culled++;
        }
    }

    static int CountNonCulledCapEligible(CrowdDetailTier[] tiers, int count, int localPlayerIndex)
    {
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == localPlayerIndex)
                continue;
            if (tiers[i] != CrowdDetailTier.TCulled)
                n++;
        }

        return n;
    }

    /// <summary>Nearest first: lower distance, then lower <paramref name="entityIds"/>.</summary>
    public static int CompareDistanceThenEntityId(int indexA, int indexB, float[] distSq, int[] entityIds)
    {
        int byDist = distSq[indexA].CompareTo(distSq[indexB]);
        if (byDist != 0)
            return byDist;
        return entityIds[indexA].CompareTo(entityIds[indexB]);
    }
}