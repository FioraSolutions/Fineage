using UnityEngine;

/// <summary>
/// Mobius move-to-pawn compares 2D center distance to the packet stop distance (MoveToPawnAdjust).
/// A moving target steps in and out of range every tick if the client treats the ring as exact;
/// <see cref="ArrivalSlackMeters"/> matches <see cref="L2PawnRange.HasReachedPawnDist"/> slack.
/// </summary>
public static class ChaseStopRing
{
    public const float ArrivalSlackMeters = 0.12f;

    public static bool IsWithin(Vector3 self, Vector3 pawn, float stopMeters)
    {
        return VectorUtils.Distance2D(self, pawn) <= stopMeters + ArrivalSlackMeters;
    }

    public static bool NeedsApproach(Vector3 self, Vector3 pawn, float stopMeters)
    {
        return VectorUtils.Distance2D(self, pawn) > stopMeters + ArrivalSlackMeters;
    }
}