using NUnit.Framework;

/// <summary>EditMode coverage for unified visibility policy (#1650, #2938).</summary>
public sealed class VisibilityManagerEditModeTests
{
    [Test]
    public void TierForDistanceSq_culls_beyond_pawn_draw_and_tier3()
    {
        float t1 = 25f * 25f;
        float t2 = 60f * 60f;
        float t3 = 120f * 120f;
        float pawn = 36f * 36f;

        Assert.AreEqual(CrowdDetailTier.T1Near,
            VisibilityDecisionPolicy.TierForDistanceSq(10f * 10f, t1, t2, t3, pawn));
        Assert.AreEqual(CrowdDetailTier.T2Mid,
            VisibilityDecisionPolicy.TierForDistanceSq(30f * 30f, t1, t2, t3, pawn));
        Assert.AreEqual(CrowdDetailTier.TCulled,
            VisibilityDecisionPolicy.TierForDistanceSq(50f * 50f, t1, t2, t3, pawn));
        Assert.AreEqual(CrowdDetailTier.TCulled,
            VisibilityDecisionPolicy.TierForDistanceSq(200f * 200f, t1, t2, t3, pawn));
    }

    [Test]
    public void PawnDrawDistanceHysteresis_keeps_visible_pawn_in_exit_band()
    {
        float t1 = 25f * 25f;
        float t2 = 60f * 60f;
        float t3 = 120f * 120f;
        float pawn = 36f * 36f;
        float margin = VisibilityDecisionPolicy.PawnDrawCullExitMarginMeters;
        float justOutsideDraw = 36f + margin * 0.5f;
        float distSq = justOutsideDraw * justOutsideDraw;

        var dist = new[] { distSq };
        var tiers = new[] { CrowdDetailTier.TCulled };
        var prevTiers = new[] { CrowdDetailTier.T2Mid };
        var prevReasons = new[] { VisibilityCullReason.None };

        VisibilityDecisionPolicy.ApplyPawnDrawDistanceHysteresis(
            dist, tiers, prevTiers, prevReasons, count: 1, t1, t2, t3, pawn);

        Assert.AreEqual(CrowdDetailTier.T2Mid, tiers[0]);
    }

    [Test]
    public void PawnDrawDistanceHysteresis_culls_when_exit_band_exceeded()
    {
        float t1 = 25f * 25f;
        float t2 = 60f * 60f;
        float t3 = 120f * 120f;
        float pawn = 36f * 36f;
        float margin = VisibilityDecisionPolicy.PawnDrawCullExitMarginMeters;
        float pastExit = 36f + margin + 0.5f;
        float distSq = pastExit * pastExit;

        var dist = new[] { distSq };
        var tiers = new[] { CrowdDetailTier.TCulled };
        var prevTiers = new[] { CrowdDetailTier.T1Near };
        var prevReasons = new[] { VisibilityCullReason.None };

        VisibilityDecisionPolicy.ApplyPawnDrawDistanceHysteresis(
            dist, tiers, prevTiers, prevReasons, count: 1, t1, t2, t3, pawn);

        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[0]);
    }

    [Test]
    public void PawnDrawDistanceHysteresis_holds_distance_culled_pawn_in_enter_band()
    {
        float t1 = 25f * 25f;
        float t2 = 60f * 60f;
        float t3 = 120f * 120f;
        float pawn = 36f * 36f;
        float margin = VisibilityDecisionPolicy.PawnDrawCullEnterMarginMeters;
        float justInsideDraw = 36f - margin * 0.5f;
        float distSq = justInsideDraw * justInsideDraw;

        var dist = new[] { distSq };
        var tiers = new[] { CrowdDetailTier.T1Near };
        var prevTiers = new[] { CrowdDetailTier.TCulled };
        var prevReasons = new[] { VisibilityCullReason.Distance };

        VisibilityDecisionPolicy.ApplyPawnDrawDistanceHysteresis(
            dist, tiers, prevTiers, prevReasons, count: 1, t1, t2, t3, pawn);

        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[0]);
    }

    [Test]
    public void PawnDrawDistanceHysteresis_shows_pawn_past_enter_threshold()
    {
        float t1 = 25f * 25f;
        float t2 = 60f * 60f;
        float t3 = 120f * 120f;
        float pawn = 36f * 36f;
        float margin = VisibilityDecisionPolicy.PawnDrawCullEnterMarginMeters;
        float wellInside = 36f - margin - 1f;
        float distSq = wellInside * wellInside;

        var dist = new[] { distSq };
        var tiers = new[] { CrowdDetailTier.T1Near };
        var prevTiers = new[] { CrowdDetailTier.TCulled };
        var prevReasons = new[] { VisibilityCullReason.Distance };

        VisibilityDecisionPolicy.ApplyPawnDrawDistanceHysteresis(
            dist, tiers, prevTiers, prevReasons, count: 1, t1, t2, t3, pawn);

        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[0]);
    }

    [Test]
    public void ApplyRenderCharacterCap_culls_farthest_over_budget()
    {
        var ids = new[] { 1, 2, 3, 4 };
        var distSq = new[] { 100f, 400f, 900f, 1600f };
        var tiers = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };

        VisibilityDecisionPolicy.ApplyRenderCharacterCap(ids, distSq, tiers, count: ids.Length, maxCharacters: 2, localPlayerIndex: -1);

        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[0]);
        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[1]);
        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[2]);
        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[3]);
    }

    [Test]
    public void ApplyRenderCharacterCap_breaks_distance_ties_by_entity_id()
    {
        var ids = new[] { 300, 100, 200 };
        var distSq = new[] { 50f, 50f, 50f };
        var tiers = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };

        VisibilityDecisionPolicy.ApplyRenderCharacterCap(ids, distSq, tiers, count: ids.Length, maxCharacters: 2, localPlayerIndex: -1);

        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[1], "lowest entityId kept");
        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[2]);
        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[0], "highest entityId culled");
    }

    [Test]
    public void ApplyRenderCharacterCap_hysteresis_keeps_recently_visible_at_cutoff()
    {
        var ids = new[] { 1, 2, 3 };
        var distSq = new[] { 100f, 400f, 405f };
        var tiers = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };
        var previous = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };

        VisibilityDecisionPolicy.ApplyRenderCharacterCap(
            ids, distSq, tiers, previous, count: ids.Length, maxCharacters: 2, localPlayerIndex: -1);

        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[0]);
        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[1]);
        Assert.AreEqual(CrowdDetailTier.T1Near, tiers[2], "sticky within cap hysteresis band");
    }

    [Test]
    public void ApplyRenderCharacterCap_hysteresis_does_not_exceed_cap_without_sticky_band()
    {
        var ids = new[] { 1, 2, 3 };
        var distSq = new[] { 100f, 400f, 2500f };
        var tiers = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };
        var previous = new[]
        {
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
            CrowdDetailTier.T1Near,
        };

        VisibilityDecisionPolicy.ApplyRenderCharacterCap(
            ids, distSq, tiers, previous, count: ids.Length, maxCharacters: 2, localPlayerIndex: -1);

        Assert.AreEqual(CrowdDetailTier.TCulled, tiers[2], "far pawn culled even if previously visible");
        Assert.AreEqual(2, CountVisible(tiers));
    }

    static int CountVisible(CrowdDetailTier[] tiers)
    {
        int n = 0;
        for (int i = 0; i < tiers.Length; i++)
            if (tiers[i] != CrowdDetailTier.TCulled)
                n++;
        return n;
    }
}