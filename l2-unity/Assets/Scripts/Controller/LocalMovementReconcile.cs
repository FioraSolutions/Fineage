using UnityEngine;

/// <summary>
/// When the server overrides the local pawn's position (ValidatePosition /
/// <c>PositionCorrection</c>) or sends a zero-length <c>MoveState</c> (origin == destination),
/// the click-to-move destination must be cleared or the client rubber-bands into blocked geodata forever.
/// </summary>
public static class LocalMovementReconcile
{
    // ValidatePosition drift in blocked caves is often 100+ L2 UU; ignore small snap jitter during an active leg.
    static float MinCorrectDriftMeters => VectorUtils.ConvertL2UuToMeters(80f);

    /// <summary>
    /// After the transform was snapped to <paramref name="authorityUnity"/>, drop a queued destination
    /// that would immediately walk back into the same blocked spot.
    /// </summary>
    public static void AfterAuthorityPositionSnap(Entity entity, Vector3 beforeUnity, Vector3 authorityUnity, int heading)
    {
        if (entity == null || entity != DomainPacketServices.LocalPlayer)
            return;

        if (heading >= 0)
        {
            Vector3 delta = authorityUnity - beforeUnity;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 0.4f * 0.4f)
                return;
        }

        float drift = VectorUtils.Distance2D(beforeUnity, authorityUnity);
        if (drift < MinCorrectDriftMeters)
            return;

        PlayerController pawn = ControllerPacketServices.Player;
        if (pawn == null || !pawn.TryGetQueuedMoveDestination(out Vector3 destination))
            return;

        Vector3 toDest = VectorUtils.To2D(destination - beforeUnity);
        Vector3 snapDelta = VectorUtils.To2D(authorityUnity - beforeUnity);
        if (toDest.sqrMagnitude > 0.01f && snapDelta.sqrMagnitude > 0.01f
            && Vector3.Dot(toDest.normalized, snapDelta.normalized) > -0.25f)
            return;

        LocalCastStop.HaltQueuedLocomotion();
    }

    /// <summary>
    /// Server <c>MoveState</c> with <c>Stop == From</c>: stand at the authoritative cell and forget the destination.
    /// </summary>
    public static void OnZeroLengthMoveState(Vector3 serverStopUnity)
    {
        PlayerController pawn = ControllerPacketServices.Player;
        if (pawn == null)
            return;

        float dist = VectorUtils.Distance2D(pawn.transform.position, serverStopUnity);
        if (dist <= 0.12f)
            return;

        Entity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            EntityWorldApply.SnapTransform(local, serverStopUnity, -1);

        LocalCastStop.HaltQueuedLocomotion();
    }
}