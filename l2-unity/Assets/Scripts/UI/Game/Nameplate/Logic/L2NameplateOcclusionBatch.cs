using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

/// <summary>
/// Batched camera→head probes for <see cref="NameplateEntryStore"/> visibility.
/// </summary>
public static class L2NameplateOcclusionBatch
{
    public const int MaxProbesPerFrame = L2NameplateScreenLayout.OverlapSphereBufferSize;

    struct Probe
    {
        public int EntryId;
        public Vector3 Anchor;
        public Transform OwnerRoot;
        public float Distance;
    }

    static readonly List<Probe> ProbeBuffer = new List<Probe>(MaxProbesPerFrame);
    static readonly List<int> HideIds = new List<int>(MaxProbesPerFrame);
    static readonly List<Probe> RaycastQueue = new List<Probe>(MaxProbesPerFrame);

    public static void ApplyHeadOcclusion(
        Dictionary<int, NameplateEntry> entries,
        Camera camera,
        LayerMask occlusionMask,
        NameplateBubbleResolver resolver)
    {
        if (camera == null || entries == null || entries.Count == 0)
            return;

        int frameCount = Time.frameCount;
        L2NameplateOcclusionRefresh.NoteCameraFrame(camera, frameCount);

        ProbeBuffer.Clear();
        HideIds.Clear();
        RaycastQueue.Clear();
        Vector3 camPos = camera.transform.position;

        foreach (KeyValuePair<int, NameplateEntry> kv in entries)
        {
            NameplateEntry e = kv.Value;
            if (!e.Visible || e.Target == null)
                continue;

            if (DomainPacketServices.LocalPlayer != null && e.Entity == DomainPacketServices.LocalPlayer)
                continue;

            bool forceProbe = resolver != null && resolver.IsHoverOrTarget(e.Target);

            Transform ownerRoot = e.Entity != null ? e.Entity.transform : e.Target;
            Vector3 anchor = e.Entity != null
                ? L2OverheadAnchor.GetWorldPos(e.Entity, e.Target)
                : e.Target.position;

            if (!L2NameplateOcclusionDecision.IsOnScreen(camera, anchor))
            {
                HideIds.Add(kv.Key);
                continue;
            }

            if (!L2NameplateOcclusionRefresh.ShouldRaycastProbe(kv.Key, frameCount, anchor, forceProbe))
            {
                if (L2NameplateOcclusionRefresh.TryGetCachedHeadVisible(kv.Key, out bool cachedVisible) && !cachedVisible)
                {
                    e.Visible = false;
                    entries[kv.Key] = e;
                }

                continue;
            }

            float dist = Vector3.Distance(camPos, anchor);
            ProbeBuffer.Add(new Probe
            {
                EntryId = kv.Key,
                Anchor = anchor,
                OwnerRoot = ownerRoot,
                Distance = dist,
            });
        }

        for (int h = 0; h < HideIds.Count; h++)
        {
            int id = HideIds[h];
            if (!entries.TryGetValue(id, out NameplateEntry hidden) || !hidden.Visible)
                continue;
            hidden.Visible = false;
            entries[id] = hidden;
        }

        int candidateCount = ProbeBuffer.Count;
        if (candidateCount == 0)
            return;

        int start = L2NameplateOcclusionRefresh.SelectProbeWindowStart(candidateCount, MaxProbesPerFrame);
        for (int i = 0; i < candidateCount && RaycastQueue.Count < MaxProbesPerFrame; i++)
        {
            int index = (start + i) % candidateCount;
            RaycastQueue.Add(ProbeBuffer[index]);
        }

        int count = RaycastQueue.Count;
        if (count == 0)
            return;

        var commands = new NativeArray<RaycastCommand>(count, Allocator.TempJob);
        var hits = new NativeArray<RaycastHit>(count, Allocator.TempJob);

        for (int i = 0; i < count; i++)
        {
            Probe p = RaycastQueue[i];
            Vector3 dir = p.Anchor - camPos;
            float len = dir.magnitude;
            if (len < 1e-4f)
            {
                commands[i] = default;
                continue;
            }

            dir /= len;
            commands[i] = new RaycastCommand(camPos, dir, len, occlusionMask, maxHits: 1);
        }

        var handle = RaycastCommand.ScheduleBatch(commands, hits, 1, default);
        handle.Complete();

        for (int i = 0; i < count; i++)
        {
            Probe p = RaycastQueue[i];
            if (!entries.TryGetValue(p.EntryId, out NameplateEntry e) || !e.Visible)
                continue;

            RaycastHit hit = hits[i];
            bool headVisible = L2NameplateOcclusionDecision.IsHeadAnchorVisible(
                hit.distance,
                p.Distance,
                hit.collider,
                p.OwnerRoot);

            L2NameplateOcclusionRefresh.MarkProbed(p.EntryId, frameCount, p.Anchor, headVisible);

            if (!headVisible)
            {
                e.Visible = false;
                entries[p.EntryId] = e;
            }
        }

        commands.Dispose();
        hits.Dispose();
    }
}