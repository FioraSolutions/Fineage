using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class TeleportTransitionEditModeTests
{
    static void CollectTilesAlongSegment(
        Vector3 fromUnity,
        Vector3 toUnity,
        int steps,
        ISet<string> into)
    {
        if (into == null || steps < 1)
            return;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector3 p = Vector3.Lerp(fromUnity, toUnity, t);
            Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(p);
            VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
            into.Add(VectorUtils.FormatSwMapName(tx, ty));
        }
    }

    [Test]
    public void Session_near_ready_destination_skips_overlay_and_completes_after_snap()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.one * 100f, destinationTilesReady: true, planarDistanceL2Uu: 10f);
        Assert.IsFalse(session.UsesOverlay);
        Assert.AreEqual(TeleportTransitionPhase.Hold, session.Phase);

        session.MarkSnapped();
        session.Advance(0.016f, destinationReady: true);
        Assert.AreEqual(TeleportTransitionPhase.Idle, session.Phase);
        Assert.AreEqual(0f, session.OverlayAlpha, 1e-4f);
    }

    [Test]
    public void Session_far_teleport_fades_out_snaps_in_hold_then_fades_in()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 50000f);
        Assert.IsTrue(session.UsesOverlay);

        session.Advance(TeleportTransitionSession.FadeOutSeconds, false);
        Assert.AreEqual(TeleportTransitionPhase.Hold, session.Phase);
        Assert.IsTrue(session.ShouldSnapNow());
        session.MarkSnapped();

        float wait = 0f;
        while (session.Phase == TeleportTransitionPhase.Hold && wait < TeleportTransitionSession.MaxWaitReadySeconds + 1f)
        {
            session.Advance(0.05f, destinationReady: wait > 0.2f);
            wait += 0.05f;
        }

        Assert.AreEqual(TeleportTransitionPhase.FadeIn, session.Phase);
        session.Advance(TeleportTransitionSession.FadeInSeconds, true);
        Assert.AreEqual(TeleportTransitionPhase.Idle, session.Phase);
    }

    [Test]
    public void Session_timeout_never_stays_opaque_forever()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 90000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, false);
        session.MarkSnapped();
        session.Advance(TeleportTransitionSession.MaxWaitReadySeconds + 0.5f, destinationReady: false);
        Assert.AreNotEqual(TeleportTransitionPhase.Hold, session.Phase);
    }

    [Test]
    public void Session_catalog_gap_stays_on_hold_past_max_wait()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 90000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, destinationReady: false);
        session.MarkSnapped();
        session.Advance(
            TeleportTransitionSession.MaxWaitReadySeconds + 2f,
            destinationReady: false,
            catalogGapBlocksTimeout: true);
        Assert.AreEqual(TeleportTransitionPhase.Hold, session.Phase);
        Assert.AreEqual(1f, session.OverlayAlpha, 1e-3f);
        Assert.IsFalse(session.ShouldBeginFadeIn(destinationReady: false, catalogGapBlocksTimeout: true));
    }

    [Test]
    public void Session_force_complete_is_abort_state()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 90000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds * 0.5f, false);
        Assert.IsTrue(session.Active);
        session.ForceComplete();
        Assert.IsFalse(session.Active);
        Assert.AreEqual(0f, session.OverlayAlpha, 1e-4f);
    }

    [Test]
    public void Session_back_to_back_from_hold_keeps_overlay_opaque()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.one, false, 80000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, false);
        Assert.AreEqual(1f, session.OverlayAlpha, 1e-3f);
        session.MarkSnapped();

        session.Begin(Vector3.one * 2f, false, 80000f);
        Assert.AreEqual(TeleportTransitionPhase.Hold, session.Phase);
        Assert.AreEqual(1f, session.OverlayAlpha, 1e-3f, "must not flash back to alpha 0");
        Assert.IsFalse(session.Snapped);
    }

    [Test]
    public void Session_back_to_back_mid_fade_out_preserves_alpha()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, false, 80000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds * 0.5f, false);
        float midAlpha = session.OverlayAlpha;
        Assert.Greater(midAlpha, 0.2f);
        Assert.Less(midAlpha, 1f);

        session.Begin(Vector3.one * 2f, false, 80000f);
        Assert.AreEqual(TeleportTransitionPhase.FadeOut, session.Phase);
        Assert.GreaterOrEqual(session.OverlayAlpha, midAlpha - 0.05f);
    }

    [Test]
    public void Streaming_focal_hold_jumps_to_destination_not_segment_tiles()
    {
        Vector3 from = VectorUtils.ConvertPosToUnity(Vector3.zero);
        Vector3 to = VectorUtils.ConvertPosToUnity(
            new Vector3(VectorUtils.SwTileSizeUu * 2f, VectorUtils.SwTileSizeUu * 2f, 0f));

        var along = new HashSet<string>();
        CollectTilesAlongSegment(from, to, 32, along);
        Assert.Greater(along.Count, 1, "segment should cross multiple map tiles");

        Vector3 focal = MapTileStreamingFocal.Resolve(from, holdActive: true, holdFocalUnity: to);
        Assert.AreEqual(to, focal);

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(focal);
        VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
        var focalTiles = new HashSet<string> { VectorUtils.FormatSwMapName(tx, ty) };
        Assert.AreEqual(1, focalTiles.Count, "hold uses one sample at destination");
        Assert.Greater(along.Count, focalTiles.Count, "lerp path would touch more tiles than a single focal sample");
    }

    [Test]
    public void Destination_readiness_treats_void_standing_tile_as_ready_when_neighbor_loaded()
    {
        var loaded = new HashSet<string>();
        var wanted = new List<string> { "10_10", "22_23" };
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile != "10_10" && tile == "22_23",
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsFalse(ready, "authored neighbour still loading");

        loaded.Add("22_23");
        ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile != "10_10" && tile == "22_23",
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsTrue(ready, "void standing tile outside Interlude client must not block readiness");
    }

    [Test]
    public void Destination_readiness_blocks_on_in_client_tile_missing_from_streaming_catalog()
    {
        const string tile = "19_20";
        Assume.That(TileStreamingManifest.Contains(tile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(tile), Is.True);

        var loaded = new HashSet<string>();
        var wanted = new List<string> { tile };
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(tile).Message);
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            _ => false,
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsFalse(ready);
    }

    [Test]
    public void Destination_readiness_requires_catalog_tiles_loaded()
    {
        var loaded = new HashSet<string> { "22_22" };
        var wanted = new List<string> { "22_22", "22_23" };
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile == "22_23",
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsFalse(ready);

        loaded.Add("22_23");
        ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile == "22_23",
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsTrue(ready);
    }

    [Test]
    public void Destination_readiness_treats_failed_catalog_tile_as_settled()
    {
        var loaded = new HashSet<string> { "22_22" };
        var wanted = new List<string> { "22_22", "22_23" };
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile == "22_22" || tile == "22_23",
            tile => tile == "22_23" ? MapTilePrefabTileLoadState.Phase.Failed : MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsTrue(ready);
    }
}