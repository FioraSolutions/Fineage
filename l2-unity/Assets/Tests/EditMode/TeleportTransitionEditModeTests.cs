using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class TeleportTransitionEditModeTests
{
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
    public void Session_back_to_back_begin_resets_phases()
    {
        var session = new TeleportTransitionSession();
        session.Begin(Vector3.one, false, 80000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, false);
        session.MarkSnapped();
        session.Begin(Vector3.one * 2f, false, 80000f);
        Assert.AreEqual(TeleportTransitionPhase.FadeOut, session.Phase);
        Assert.IsFalse(session.Snapped);
    }

    [Test]
    public void Streaming_focal_hold_jumps_to_destination_not_segment_tiles()
    {
        Vector3 from = Vector3.zero;
        Vector3 to = new Vector3(500f, 0f, 500f);

        var along = new HashSet<string>();
        MapTileStreamingFocal.CollectTilesAlongSegment(from, to, 24, along);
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
    public void Destination_readiness_requires_catalog_tiles_loaded()
    {
        var loaded = new HashSet<string> { "22_22" };
        var wanted = new List<string> { "22_22", "22_23" };
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile == "22_23");
        Assert.IsFalse(ready);

        loaded.Add("22_23");
        ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            tile => tile == "22_23");
        Assert.IsTrue(ready);
    }
}