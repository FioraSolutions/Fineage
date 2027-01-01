using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Local click-to-move prediction waypoints from client geodata pathfinding (#3185 Phase 1).
/// Server <c>MoveState</c> legs stay direct; this queue is cleared on authority reconcile.
/// </summary>
public static class LocalPathWaypointQueue
{
    static readonly Queue<Vector3> Pending = new Queue<Vector3>();
    static Vector3 _activeTarget;
    static bool _hasActiveTarget;
    static float _stopRange = 0.1f;
    static bool _runningGait;

    public static bool HasPendingOrActive => _hasActiveTarget || Pending.Count > 0;

    public static void Clear()
    {
        Pending.Clear();
        _hasActiveTarget = false;
        _activeTarget = default;
    }

    public static void Begin(IReadOnlyList<Vector3> waypointCenters, float stopRange, bool runningGait)
    {
        Clear();
        _stopRange = stopRange > 0f ? stopRange : 0.1f;
        _runningGait = runningGait;

        if (waypointCenters != null)
        {
            for (int i = 0; i < waypointCenters.Count; i++)
                Pending.Enqueue(waypointCenters[i]);
        }

        PromoteNext();
    }

    static void PromoteNext()
    {
        if (Pending.Count > 0)
        {
            _activeTarget = Pending.Dequeue();
            _hasActiveTarget = true;
            return;
        }

        _hasActiveTarget = false;
        _activeTarget = default;
    }

    /// <summary>Build a <see cref="MovementTarget"/> for the current local path segment, if any.</summary>
    public static bool TryCreateMovementTarget(out MovementTarget target)
    {
        if (!_hasActiveTarget)
        {
            target = default;
            return false;
        }

        target = new MovementTarget(_activeTarget, _stopRange, _runningGait);
        return true;
    }

    /// <summary>After the pawn reached the active segment, advance to the next waypoint when one exists.</summary>
    public static bool TryAdvanceAfterArrival(out MovementTarget next)
    {
        next = default;
        if (!_hasActiveTarget)
            return false;

        if (Pending.Count == 0)
        {
            _hasActiveTarget = false;
            _activeTarget = default;
            return false;
        }

        PromoteNext();
        if (!_hasActiveTarget)
            return false;

        next = new MovementTarget(_activeTarget, _stopRange, _runningGait);
        return true;
    }
}