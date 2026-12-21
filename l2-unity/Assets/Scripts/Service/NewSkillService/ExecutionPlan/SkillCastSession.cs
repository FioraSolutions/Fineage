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

    public void Cancel()
    {
        if (State == SkillCastState.Completed || State == SkillCastState.Canceled || State == SkillCastState.Faulted)
            return;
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

    public void Complete()
    {
        if (State == SkillCastState.Completed || State == SkillCastState.Faulted || State == SkillCastState.Canceled)
            return;
        State = SkillCastState.Completed;
        EndDrivers();
    }

    void EndDrivers()
    {
        if (_resourcesHeld)
        {
            _resources.Release(CastId);
            _resourcesHeld = false;
        }
        _visual.EndCast(CastId);
        _facing.EndCast(CastId);
    }

    void EnsureLive()
    {
        if (State == SkillCastState.Canceled || State == SkillCastState.Faulted || State == SkillCastState.Completed)
            throw new InvalidOperationException("[SkillCastSession] cast " + CastId + " is not live (state=" + State + ")");
    }
}