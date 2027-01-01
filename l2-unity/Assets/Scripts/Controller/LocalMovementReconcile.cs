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

    /// <summary>Zero-length <c>MoveState</c> tolerance (metres), shared with <c>NewMoveToIntention</c>.</summary>
    public const float ZeroLengthStopMeters = 0.12f;

    static bool _hasLocalMoveOrigin;
    static Vector3 _localMoveOrigin;
    static int _localMoveSerial;
    static int _answeredLocalMoveSerial;

    /// <summary>Increments on each click-side local move prediction; pathfind callbacks must match.</summary>
    public static int CurrentLocalMoveSerial => _localMoveSerial;

    /// <summary>True while <paramref name="serial"/> is still the latest click and no server move leg answered it.</summary>
    public static bool LocalMovePredictionStillPending(int serial)
    {
        return serial == _localMoveSerial && _answeredLocalMoveSerial != serial;
    }

    /// <summary>
    /// The click started local predicted locomotion from <paramref name="originUnity"/>; the next server
    /// movement answer (MoveState / StopMove / PositionCorrection) belongs to this click.
    /// </summary>
    public static void NoteLocalMovePrediction(Vector3 originUnity)
    {
        _hasLocalMoveOrigin = true;
        _localMoveOrigin = originUnity;
        _localMoveSerial++;
    }

    /// <summary>The server answered the outstanding local click with a real move leg (non zero-length MoveState).</summary>
    public static void NoteServerMoveLeg()
    {
        _answeredLocalMoveSerial = _localMoveSerial;
    }

    /// <summary>
    /// Local hero cannot move by its own order: crowd control (petrification / TURN_STONE, paralyze, stun, sleep,
    /// root) or server-confirmed sitting. Used to skip click-to-move prediction, which the zone refuses anyway.
    /// </summary>
    public static bool IsLocalPlayerMovementBlocked()
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null)
            return false;

        if (local.Identity != null
            && PostureTracker.LogicalOf(local.Identity.Id) == PostureLogical.Sitting)
            return true;

        return AbnormalVisualCatalog.BlocksVoluntaryMovement(
            local.AbnormalEffectMask,
            local.SpecialAbnormalEffectMask,
            local.TargetEffects);
    }

    /// <summary>Self abnormal list changed — drop queued locomotion when a new immobilize buff lands.</summary>
    public static void OnSelfAbnormalEffectsUpdated()
    {
        if (IsLocalPlayerMovementBlocked())
            LocalCastStop.HaltQueuedLocomotion();
    }

    /// <summary>
    /// The zone still has <paramref name="entity"/> seated (last <c>ChangeWaitType</c> was WT_SITTING).
    /// A zero-length <c>MoveState</c> is the zone refusing / ending a move in place, so while seated it must not
    /// stand the pawn up; only a real move leg (or the zone's own stand-up) does.
    /// </summary>
    public static bool IsSeatedByServer(Entity entity)
    {
        return entity != null
            && entity.Identity != null
            && PostureTracker.LogicalOf(entity.Identity.Id) == PostureLogical.Sitting;
    }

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

        LocalPathWaypointQueue.Clear();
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
        if (dist <= ZeroLengthStopMeters)
        {
            // Already on the stop cell: only a stop that answers the outstanding click (or a hero the zone
            // will not let move) may drop the queued destination; an older stop must not cancel a newer click.
            if (ZeroLengthStopAnswersLatestLocalMove(serverStopUnity) || IsLocalPlayerMovementBlocked())
                LocalCastStop.HaltQueuedLocomotion();
            return;
        }

        Entity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            EntityWorldApply.SnapTransform(local, serverStopUnity, -1);

        LocalCastStop.HaltQueuedLocomotion();
    }

    /// <summary>
    /// The zero-length stop sits on the origin of the latest click prediction and no server leg has
    /// answered that click yet, so it is the zone refusing / ending that very move.
    /// </summary>
    static bool ZeroLengthStopAnswersLatestLocalMove(Vector3 serverStopUnity)
    {
        if (!_hasLocalMoveOrigin || _answeredLocalMoveSerial == _localMoveSerial)
            return false;

        if (VectorUtils.Distance2D(_localMoveOrigin, serverStopUnity) > ZeroLengthStopMeters)
            return false;

        _answeredLocalMoveSerial = _localMoveSerial;
        return true;
    }

    /// <summary>
    /// Inbound <see cref="Fineage.Net.Contract.NetOpcode.ActionFailed"/>: retail unlock with no movement, cast, or gait side effects.
    /// </summary>
    public static void OnActionFailed()
    {
        if (_hasLocalMoveOrigin && _answeredLocalMoveSerial != _localMoveSerial)
            _answeredLocalMoveSerial = _localMoveSerial;

        PlayerStateMachine sm = PlayerStatePacketServices.PlayerState;
        sm?.ReleaseActionFailedUnlock();
    }
}
