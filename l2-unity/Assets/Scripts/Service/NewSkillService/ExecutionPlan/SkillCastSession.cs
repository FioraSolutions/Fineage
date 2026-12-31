using System;

/// <summary>
/// Single owner of one cast's combat lifecycle. Animation may be detached on preempt while the session finishes hits through
/// <see cref="ISkillDamageGate"/>.
/// </summary>
public sealed class SkillCastSession
{
    public SkillCastId CastId { get; }
    public SkillCastSnapshot Snapshot { get; }
    public SkillTimelinePlan Timeline { get; }
    public SkillCastState State { get; private set; }
    public bool AnimationDetached { get; private set; }
    /// <summary>Release (animation contact / server) happened for this cast.</summary>
    public bool HasReleased => _released;
    /// <summary>Reason this session ended; meaningful once <see cref="Ended"/>.</summary>
    public SkillCastEndReason EndReason { get; private set; }
    public bool Ended =>
        State == SkillCastState.Completed || State == SkillCastState.Canceled || State == SkillCastState.Faulted;
    public ISkillDamageGate DamageGate { get; }

    readonly ISkillFacingDriver _facing;
    readonly ISkillVisualDirector _visual;
    readonly ISkillCastResourceRegistry _resources;
    readonly MagicSkillUseDto _magic;
    bool _released;
    bool _resourcesHeld;

    internal SkillCastSession(
        SkillCastSnapshot snapshot,
        SkillTimelinePlan timeline,
        ISkillFacingDriver facing,
        ISkillVisualDirector visual,
        ISkillDamageGate damageGate,
        ISkillCastResourceRegistry resources,
        MagicSkillUseDto magic)
    {
        Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        CastId = snapshot.CastId;
        _facing = facing ?? throw new ArgumentNullException(nameof(facing));
        _visual = visual ?? throw new ArgumentNullException(nameof(visual));
        DamageGate = damageGate ?? throw new ArgumentNullException(nameof(damageGate));
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        _magic = magic;
        State = SkillCastState.Created;
    }

    /// <summary>
    /// Opens resources and presentation drivers. Exceptions leave through <c>finally</c> so a broken plan never leaks a lease
    /// or animation channel.
    /// </summary>
    public void Start()
    {
        if (State != SkillCastState.Created)
            throw new InvalidOperationException("[SkillCastSession] Start called in state " + State + " for " + CastId);
        if (Timeline.IsBroken)
        {
            State = SkillCastState.Faulted;
            throw new InvalidOperationException(
                "[SkillCastSession] skill=" + Timeline.SkillId + " cast " + CastId + " has a broken timeline plan");
        }

        bool acquired = false;
        try
        {
            _resources.Acquire(
                CastId,
                Snapshot.Actor.Pawn,
                Snapshot.ServerCastTimeMs,
                SkillExecutionPlanResolver.CastChannel,
                _magic);
            acquired = true;
            _resourcesHeld = true;
            _facing.BeginCast(Snapshot);
            _visual.BeginCast(this);
            State = SkillCastState.Casting;
        }
        catch
        {
            State = SkillCastState.Faulted;
            throw;
        }
        finally
        {
            if (State == SkillCastState.Faulted && acquired)
            {
                _resources.Release(CastId);
                _resourcesHeld = false;
            }
        }
    }

    public void NotifyReleased(int atMs)
    {
        EnsureLive();
        if (_released)
            return;
        _released = true;
        SkillCastEndLedger.MarkReleased(CastId.CasterObjectId);
        State = Timeline.Release.FlightMs > 0f && !Snapshot.IsSelfTarget
            ? SkillCastState.InFlight
            : SkillCastState.AwaitingImpact;
        DamageGate.NotifyReleaseOrImpact(atMs);
    }

    public void NotifyImpact(int atMs)
    {
        EnsureLive();
        DamageGate.NotifyReleaseOrImpact(atMs);
        if (State == SkillCastState.InFlight || State == SkillCastState.AwaitingImpact || State == SkillCastState.Released)
            State = SkillCastState.AwaitingImpact;
    }

    public void NotifyRows(int atMs) => DamageGate.NotifyRowsReceived(atMs);

    public void Cancel() => Cancel(SkillCastEndReason.Cancelled);

    /// <summary>Ends the cast as cancelled with an explicit reason. The first end wins.</summary>
    public void Cancel(SkillCastEndReason reason)
    {
        if (State == SkillCastState.Completed || State == SkillCastState.Canceled || State == SkillCastState.Faulted)
            return;
        EndReason = reason;
        DamageGate.Cancel();
        State = SkillCastState.Canceled;
        EndDrivers();
    }

    public void Preempt()
    {
        if (State == SkillCastState.Completed || State == SkillCastState.Canceled || State == SkillCastState.Faulted)
            return;
        DamageGate.Preempt();
        if (!AnimationDetached)
        {
            _visual.DetachAnimation(CastId);
            AnimationDetached = true;
        }
    }

    /// <summary>
    /// A newer cast of the same caster replaced this one (#2870). This cast's lease and animation hold are released and its
    /// presentation drivers end now, but the damage gate stays open and the session stays not-ended, so hit rows still in
    /// flight (a projectile that has not landed) are delivered through this session later. The pipeline closes it with
    /// <see cref="Complete"/> / <see cref="Cancel(SkillCastEndReason)"/> once that delivery (or its timeout) happened.
    /// </summary>
    public void SupersedeKeepingDelivery()
    {
        if (Ended)
            return;
        Preempt();
        EndReason = SkillCastEndReason.Superseded;
        EndDrivers();
    }

    /// <summary>
    /// The run of this cast ended while its hit rows were received but the impact is still pending (#2870 review). The
    /// lease, the animation hold and the presentation drivers are released now, so nothing of the finished cast blocks
    /// socials or a newer cast; the damage gate stays open and the session stays not-ended until the delivery or its
    /// timeout, when the pipeline closes it with Complete / Cancel.
    /// </summary>
    public void ReleasePresentationKeepingDelivery()
    {
        if (Ended)
            return;
        Preempt();
        EndReason = SkillCastEndReason.Completed;
        EndDrivers();
    }

    /// <summary>Release the cast lease only; presentation drivers stay alive for deferred shoot/hit parts.</summary>
    public void ReleaseResourcesOnly()
    {
        if (!_resourcesHeld)
            return;
        _resources.Release(CastId);
        _resourcesHeld = false;
    }

    public void Complete()
    {
        if (State == SkillCastState.Completed || State == SkillCastState.Faulted || State == SkillCastState.Canceled)
            return;
        State = SkillCastState.Completed;
        EndReason = SkillCastEndReason.Completed;
        EndDrivers();
    }

    bool _driversEnded;

    void EndDrivers()
    {
        // Idempotent: a superseded session already ended its drivers (and released its resources) when the newer cast
        // started; its later Complete/Cancel must not end the newer cast's facing or release anything again.
        if (_driversEnded)
            return;
        _driversEnded = true;
        if (_resourcesHeld)
        {
            _resources.Release(CastId);
            _resourcesHeld = false;
        }
        SkillCastEndLedger.CastEndRecord record = SkillCastEndLedger.ForPipelineCast(CastId.CasterObjectId, CastId.Generation);
        bool hasReleased = _released || (record != null && record.HasReleased);
        // Do NOT mark the record ended here: EndCastWithReason owns the audio-end idempotency and would see its own
        // record as "already ended" and skip stopping *_cast / voices and cancelling the release timer.
        // A Completed end has no audio end, so it records itself here.
        if (record != null && !record.Ended && EndReason == SkillCastEndReason.Completed)
        {
            record.Ended = true;
            record.Reason = EndReason;
        }
        if (record != null && EndReason != SkillCastEndReason.Completed && !hasReleased)
            record.SuppressPendingParts = true;
        // Audio end is decided by (reason, hasReleased) and by channel ownership (castId), never by the lease/hold:
        // the session releases those just above, so a later ReleaseCaster would see nothing held.
        // Only while this session's cast is still the caster's current cast: a superseded session ending after the
        // newer cast started must never end the newer cast's audio.
        // record == null means ClearLive already unbound this session's pipeline cast (it ended earlier): a late
        // Superseded end from PruneStale must not end the audio of the caster's newer cast.
        SkillCastEndLedger.CastEndRecord current = SkillCastEndLedger.CurrentOf(CastId.CasterObjectId);
        if (EndReason != SkillCastEndReason.Completed &&
            record != null &&
            ReferenceEquals(record, current))
            SkillCastSound.EndCastWithReason(
                CastId.CasterObjectId, EndReason, "session-end", CastId.Generation);
        if (record != null && !record.Ended)
        {
            // Superseded session that is no longer the caster's current cast: audio belongs to the newer cast.
            record.Ended = true;
            record.Reason = EndReason;
        }
        _visual.EndCast(CastId, EndReason);
        _facing.EndCast(CastId);
    }

    void EnsureLive()
    {
        if (State == SkillCastState.Canceled || State == SkillCastState.Faulted || State == SkillCastState.Completed)
            throw new InvalidOperationException("[SkillCastSession] cast " + CastId + " is not live (state=" + State + ")");
    }
}