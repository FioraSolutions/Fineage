using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2974 / #3066 PR3 — zero-GC animator clip reads and nameplate roster/occlusion throttle policies.
/// </summary>
public sealed class CrowdPerfPr3ClipInfoNameplate3066EditModeTests
{
    [Test]
    public void Animator_clip_scratch_reuses_list_capacity_without_array_alloc_api()
    {
        var buffer = new List<AnimatorClipInfo>(4);
        buffer.Add(default);

        AnimatorLayerClipInfoScratch.FillCurrent(animator: null, 0, buffer);
        Assert.AreEqual(0, buffer.Count);

        Assert.IsFalse(AnimatorLayerClipInfoScratch.TryGetPrimaryClipName(buffer, out _));
    }

    [Test]
    public void Roster_scan_always_refreshes_untracked_and_near_entities()
    {
        const int id = 42;
        Assert.IsTrue(L2NameplateRosterScanPolicy.ShouldRefreshRosterEntity(
            id, frameCount: 1, sqrDistanceToPlayer: 900f, alreadyTracked: false));

        float nearSq = L2NameplateRosterScanPolicy.NearRefreshDistanceSq * 0.25f;
        Assert.IsTrue(L2NameplateRosterScanPolicy.ShouldRefreshRosterEntity(
            id, frameCount: 1, sqrDistanceToPlayer: nearSq, alreadyTracked: true));
    }

    [Test]
    public void Roster_scan_staggers_far_tracked_entities()
    {
        const int id = 7;
        float farSq = L2NameplateRosterScanPolicy.NearRefreshDistanceSq * 4f;

        bool anySkipped = false;
        bool anyRun = false;
        for (int frame = 0; frame < L2NameplateRosterScanPolicy.FarStaggerPeriodFrames; frame++)
        {
            bool refresh = L2NameplateRosterScanPolicy.ShouldRefreshRosterEntity(
                id, frame, farSq, alreadyTracked: true);
            if (refresh)
                anyRun = true;
            else
                anySkipped = true;
        }

        Assert.IsTrue(anyRun);
        Assert.IsTrue(anySkipped);
    }

    [Test]
    public void Occlusion_refresh_skips_stationary_probes_until_interval_elapses()
    {
        L2NameplateOcclusionRefresh.ClearAll();
        const int id = 99;
        Vector3 anchor = new Vector3(10f, 0f, 5f);

        Assert.IsTrue(L2NameplateOcclusionRefresh.ShouldRaycastProbe(id, 10, anchor, forceImmediate: false));
        L2NameplateOcclusionRefresh.MarkProbed(id, 10, anchor, headVisible: true);

        Assert.IsFalse(L2NameplateOcclusionRefresh.ShouldRaycastProbe(id, 11, anchor, forceImmediate: false));
        Assert.IsTrue(L2NameplateOcclusionRefresh.ShouldRaycastProbe(id, 13, anchor, forceImmediate: false));

        Vector3 moved = anchor + Vector3.right * 0.5f;
        Assert.IsTrue(
            L2NameplateOcclusionRefresh.ShouldRaycastProbe(id, 11, moved, forceImmediate: false),
            "Anchor movement must invalidate throttle immediately");
    }

    [Test]
    public void Occlusion_refresh_force_immediate_overrides_throttle()
    {
        L2NameplateOcclusionRefresh.ClearAll();
        const int id = 3;
        Vector3 anchor = Vector3.zero;
        L2NameplateOcclusionRefresh.MarkProbed(id, 5, anchor, headVisible: true);

        Assert.IsTrue(L2NameplateOcclusionRefresh.ShouldRaycastProbe(id, 6, anchor, forceImmediate: true));
    }

    [Test]
    public void Occlusion_probe_window_rotates_with_frame()
    {
        Assert.AreEqual(0, L2NameplateOcclusionRefresh.SelectProbeWindowStart(100, maxProbes: 32));
        L2NameplateOcclusionRefresh.NoteCameraFrame(camera: null, frameCount: 17);
        Assert.AreEqual(17, L2NameplateOcclusionRefresh.SelectProbeWindowStart(100, maxProbes: 32));
    }

    [Test]
    public void Cached_occlusion_head_visibility_survives_skipped_frames()
    {
        L2NameplateOcclusionRefresh.ClearAll();
        const int id = 55;
        L2NameplateOcclusionRefresh.MarkProbed(id, 0, Vector3.up, headVisible: false);
        Assert.IsTrue(L2NameplateOcclusionRefresh.TryGetCachedHeadVisible(id, out bool visible));
        Assert.IsFalse(visible);
    }
}