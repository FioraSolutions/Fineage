using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stationary / camera-stable occlusion probe throttle with rotated batch windows (#2974 / #3066).
/// </summary>
public static class L2NameplateOcclusionRefresh
{
    public const int MinFramesBetweenStationaryProbes = 3;
    public const float AnchorMoveInvalidateSq = 0.04f;

    struct ProbeCache
    {
        public int LastProbeFrame;
        public Vector3 LastAnchor;
        public bool LastHeadVisible;
    }

    static readonly Dictionary<int, ProbeCache> Cache = new Dictionary<int, ProbeCache>(128);
    static Vector3 _lastCameraPosition;
    static bool _hasCameraPosition;
    static int _rotationOffset;

    public static void NoteCameraFrame(Camera camera, int frameCount)
    {
        _rotationOffset = frameCount;
        if (camera == null)
            return;

        Vector3 pos = camera.transform.position;
        if (_hasCameraPosition && (pos - _lastCameraPosition).sqrMagnitude > 0.0001f)
            Cache.Clear();
        _lastCameraPosition = pos;
        _hasCameraPosition = true;
    }

    public static void ClearEntity(int entityId) => Cache.Remove(entityId);

    public static void ClearAll() => Cache.Clear();

    public static bool ShouldRaycastProbe(
        int entityId,
        int frameCount,
        Vector3 anchor,
        bool forceImmediate)
    {
        if (forceImmediate)
            return true;
        if (!Cache.TryGetValue(entityId, out ProbeCache cache))
            return true;
        if ((anchor - cache.LastAnchor).sqrMagnitude > AnchorMoveInvalidateSq)
            return true;
        return frameCount - cache.LastProbeFrame >= MinFramesBetweenStationaryProbes;
    }

    public static bool TryGetCachedHeadVisible(int entityId, out bool headVisible)
    {
        if (Cache.TryGetValue(entityId, out ProbeCache cache))
        {
            headVisible = cache.LastHeadVisible;
            return true;
        }

        headVisible = true;
        return false;
    }

    public static void MarkProbed(int entityId, int frameCount, Vector3 anchor, bool headVisible)
    {
        Cache[entityId] = new ProbeCache
        {
            LastProbeFrame = frameCount,
            LastAnchor = anchor,
            LastHeadVisible = headVisible,
        };
    }

    public static int SelectProbeWindowStart(int candidateCount, int maxProbes)
    {
        if (candidateCount <= maxProbes || maxProbes <= 0)
            return 0;
        return _rotationOffset % candidateCount;
    }
}