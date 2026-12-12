using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// Identity of one playback: the pawn generation plus the lease it was started under. A playable /
/// state machine behaviour captures it when the phase starts and hands it back with its finish, so a
/// duplicate finish of an earlier phase (even with the same clip name) or a finish from an older
/// generation's model can only match the lease it was started for.
/// </summary>
public readonly struct PhaseToken
{
    public readonly EntityHandle Entity;
    /// <summary>The phase lease a playable was started under (CastClipPlayable); 0 for a state enter token.</summary>
    public readonly long LeaseId;
    /// <summary>The pawn's state-enter ordinal an animator state behaviour recorded in OnStateEnter; 0 for a lease token.</summary>
    public readonly long EnterOrdinal;

    public PhaseToken(EntityHandle entity, long leaseId, long enterOrdinal = 0)
    {
        Entity = entity;
        LeaseId = leaseId;
        EnterOrdinal = enterOrdinal;
    }

    /// <summary>Names exactly one playback: a lease, or one state enter.</summary>
    public bool IsValid => Entity.Generation > 0 && (LeaseId > 0 || EnterOrdinal > 0);

    public override string ToString() => Entity + " lease=" + LeaseId + " enter=" + EnterOrdinal;
}

/// <summary>
/// The right to finish one phase on one pawn's track. Issued by <see cref="TrackOwnerRegistry.Acquire"/>;
/// every completion, cancel or release names its lease, and a lease that is no longer the track's
/// current one (preempted, cancelled, released, or from an older pawn generation) is a no-op.
/// </summary>
public sealed class TrackLease
{
    public readonly EntityHandle Entity;
    public readonly long RunId;
    public readonly int PhaseId;
    public readonly long LeaseId;
    public readonly string ExpectedFinishName;
    internal readonly TaskCompletionSource<PhaseAwaitResult> Tcs;

    /// <summary>The state enter bound to this phase (0 until one is bound). Only a finish carrying this
    /// ordinal can complete the phase through the state-behaviour path.</summary>
    public long EnterOrdinal { get; internal set; }

    internal TrackLease(EntityHandle entity, long runId, int phaseId, long leaseId, string expectedFinishName)
    {
        Entity = entity;
        RunId = runId;
        PhaseId = phaseId;
        LeaseId = leaseId;
        ExpectedFinishName = expectedFinishName;
        // Continuations never run inline inside Complete/Cancel: the registry is consistent before
        // any awaiting run resumes (#2152 P1.2).
        Tcs = new TaskCompletionSource<PhaseAwaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task<PhaseAwaitResult> Task => Tcs.Task;

    public PhaseToken Token => new PhaseToken(Entity, LeaseId);

    public override string ToString() =>
        "lease=" + LeaseId + " run=" + RunId + " phase=" + PhaseId + " " + Entity + " expect=" + ExpectedFinishName;
}

/// <summary>
/// One skill run on one pawn generation, registered once before its first phase
/// (<see cref="TrackOwnerRegistry.BeginRun"/>). Cancel / despawn / a newer run end the run itself,
/// not only the phase that happens to be playing, so a cancel that lands between two phases (no live
/// phase lease) still stops the chain: every next phase asks <see cref="IsLive"/> first.
/// </summary>
public sealed class RunLease
{
    public readonly EntityHandle Entity;
    public readonly long RunId;

    internal RunLease(EntityHandle entity, long runId)
    {
        Entity = entity;
        RunId = runId;
    }

    /// <summary>Null while the run may play its next phase; otherwise how the run was ended from outside.</summary>
    public PhaseAwaitResult? EndedBy { get; private set; }

    /// <summary>True after the run's own exit (<see cref="TrackOwnerRegistry.EndRun"/>).</summary>
    public bool Finished { get; private set; }

    public bool IsLive => EndedBy == null && !Finished;

    internal bool TryEnd(PhaseAwaitResult result)
    {
        if (!IsLive)
            return false;
        EndedBy = result;
        return true;
    }

    internal bool TryFinish()
    {
        if (Finished)
            return false;
        Finished = true;
        return true;
    }

    public override string ToString() => "run=" + RunId + " " + Entity + " endedBy=" + (EndedBy?.ToString() ?? "-");
}

/// <summary>
/// Single owner of "who holds a pawn's animation track". Replaces the per-objectId TCS map, the
/// expected-finish-name map and the subscribed set that used to live apart in the animation managers.
/// Every mutation names a lease or an <see cref="EntityHandle"/>; stale ones are no-ops, so a
/// late callback from a preempted/cancelled run or a despawned pawn can never touch the current one.
/// </summary>
public sealed class TrackOwnerRegistry
{
    /// <summary>Per objectId: the last generation handed out and whether it is registered now.</summary>
    struct GenerationState
    {
        public int Generation;
        public bool IsRegistered;
    }

    readonly Dictionary<int, GenerationState> _generation = new Dictionary<int, GenerationState>();
    readonly Dictionary<int, TrackLease> _live = new Dictionary<int, TrackLease>();
    readonly Dictionary<int, RunLease> _runs = new Dictionary<int, RunLease>();
    readonly HashSet<EntityHandle> _subscribed = new HashSet<EntityHandle>();
    long _nextLeaseId;
    long _nextEnterOrdinal;
    /// <summary>
    /// Per objectId: the newest state enter no phase has claimed yet. Only the newest is kept: an enter
    /// that arrives before its phase's Acquire (exit-time transition) is the latest one by construction.
    /// </summary>
    readonly Dictionary<int, (long Ordinal, string StateName)> _unclaimedEnter =
        new Dictionary<int, (long Ordinal, string StateName)>();

    /// <summary>
    /// Registers a pawn and returns its new generation. Registering an objectId that is already
    /// registered replaces the pawn (a new body/model): the old generation is retired first exactly as
    /// by <see cref="Unregister"/> (its run and phase end Cancelled, its subscription is dropped), so
    /// nothing of the old model can reach the new one. Generations start at 1; 0 is never valid.
    /// </summary>
    public EntityHandle Register(int objectId)
    {
        if (TryGetHandle(objectId, out EntityHandle current))
            Unregister(current);

        _generation.TryGetValue(objectId, out GenerationState state);
        state.Generation++;
        state.IsRegistered = true;
        _generation[objectId] = state;
        return new EntityHandle(objectId, state.Generation);
    }

    /// <summary>The current pawn generation, or false when the objectId is not registered.</summary>
    public bool TryGetHandle(int objectId, out EntityHandle handle)
    {
        if (_generation.TryGetValue(objectId, out GenerationState state) && state.IsRegistered)
        {
            handle = new EntityHandle(objectId, state.Generation);
            return true;
        }

        handle = default;
        return false;
    }

    /// <summary>True only for the registered generation of a registered pawn (never for default / gen 0).</summary>
    public bool IsCurrent(EntityHandle handle) =>
        handle.Generation > 0 &&
        _generation.TryGetValue(handle.ObjectId, out GenerationState state) &&
        state.IsRegistered &&
        state.Generation == handle.Generation;

    /// <summary>
    /// Registers run <paramref name="runId"/> as the pawn's current run, before its first phase. The
    /// previous run of the pawn (if still live) ends Preempted together with its phase. Stale or
    /// unregistered handle: throws (a run on a pawn that is gone is a caller bug).
    /// </summary>
    public RunLease BeginRun(EntityHandle entity, long runId)
    {
        RequireCurrent(entity, "begin run=" + runId);
        var run = new RunLease(entity, runId);
        // A run's first phase is triggered after its Acquire, so no earlier enter can belong to it.
        _unclaimedEnter.Remove(entity.ObjectId);
        _runs.TryGetValue(entity.ObjectId, out RunLease previous);
        _runs[entity.ObjectId] = run;
        if (previous != null && previous.TryEnd(PhaseAwaitResult.Preempted))
            EndLiveLease(entity.ObjectId, PhaseAwaitResult.Preempted);
        return run;
    }

    /// <summary>The pawn's current (last begun) run, live or not.</summary>
    public bool TryGetRun(EntityHandle entity, out RunLease run)
    {
        if (IsCurrent(entity) && _runs.TryGetValue(entity.ObjectId, out run) && run.Entity.Equals(entity))
            return true;
        run = null;
        return false;
    }

    /// <summary>
    /// The run's own exit. Idempotent. A run that ended without an outside end is now finished, so a
    /// later cancel of the pawn does not report it.
    /// </summary>
    public bool EndRun(RunLease run) => run != null && run.TryFinish();

    /// <summary>
    /// Takes the track for a phase of <paramref name="run"/>. The run must be the pawn's current live
    /// run of the current generation; anything else is a caller bug and throws (the runner checks
    /// <see cref="RunLease.IsLive"/> before every phase, synchronously before this call).
    /// </summary>
    public TrackLease Acquire(RunLease run, int phaseId, string expectedFinishName)
    {
        RequireLiveRun(run, "acquire phase=" + phaseId + " expect=" + expectedFinishName);
        var lease = new TrackLease(run.Entity, run.RunId, phaseId, ++_nextLeaseId, expectedFinishName);
        _live.TryGetValue(run.Entity.ObjectId, out TrackLease previous);
        _live[run.Entity.ObjectId] = lease;
        // The state may already have been entered (exit-time transition) before this Acquire.
        // Only an enter of this phase's own state (name match) is taken; any other is stale.
        if (_unclaimedEnter.TryGetValue(run.Entity.ObjectId, out var enteredFirst))
        {
            if (FinishNameMatches(enteredFirst.StateName, expectedFinishName))
                lease.EnterOrdinal = enteredFirst.Ordinal;
            _unclaimedEnter.Remove(run.Entity.ObjectId);
        }
        previous?.Tcs.TrySetResult(PhaseAwaitResult.Preempted);
        return lease;
    }

    /// <summary>The lease currently holding the pawn's track, if any.</summary>
    public bool TryGetLive(EntityHandle entity, out TrackLease lease)
    {
        if (_live.TryGetValue(entity.ObjectId, out lease) && lease.Entity.Equals(entity))
            return true;

        lease = null;
        return false;
    }

    /// <summary>
    /// The live lease a playback token names: the same lease id (playable), or the state enter that was
    /// bound to the lease (state behaviour). A finish from an earlier phase's playback names an older
    /// lease / enter and matches nothing.
    /// </summary>
    public bool TryGetLive(PhaseToken token, out TrackLease lease)
    {
        if (token.IsValid && TryGetLive(token.Entity, out lease))
        {
            if (token.LeaseId > 0 ? lease.LeaseId == token.LeaseId : lease.EnterOrdinal == token.EnterOrdinal)
                return true;
        }

        lease = null;
        return false;
    }

    /// <summary>
    /// An animator state behaviour entered state <paramref name="stateName"/> (OnStateEnter) on pawn
    /// generation <paramref name="entity"/>. The enter gets the next ordinal. If the live phase expects
    /// this state, the enter is bound to it — also when the phase already had an enter (a re-enter of the
    /// same state rebinds the same phase, it never leaks to the next one). Otherwise the enter waits for
    /// the next Acquire, which takes it only if its name matches. Stale generation: default token.
    /// </summary>
    public PhaseToken RecordStateEnter(EntityHandle entity, string stateName)
    {
        if (!IsCurrent(entity))
            return default;

        long ordinal = ++_nextEnterOrdinal;
        if (TryGetLive(entity, out TrackLease live) && FinishNameMatches(stateName, live.ExpectedFinishName))
        {
            live.EnterOrdinal = ordinal;
            _unclaimedEnter.Remove(entity.ObjectId);
        }
        else
        {
            _unclaimedEnter[entity.ObjectId] = (ordinal, stateName);
        }

        return new PhaseToken(entity, 0, ordinal);
    }

    /// <summary>
    /// The one finish-name rule: the finished/entered name is the expected phase name, directly or
    /// through the override completion event name. Used by the finish path and by enter binding.
    /// </summary>
    public static bool FinishNameMatches(string name, string expectedName)
    {
        if (string.IsNullOrEmpty(name) || expectedName == null)
            return false;
        return string.Equals(name, expectedName, StringComparison.Ordinal) ||
               string.Equals(SkillAnimationDatabase.ResolveOverrideCompletionEventName(name), expectedName, StringComparison.Ordinal);
    }

    public bool HasLive(int objectId) => _live.ContainsKey(objectId);

    /// <summary>
    /// A phase of <paramref name="run"/> that plays nothing (an unplayable take): any phase still on
    /// the track ends Preempted; the run stays the owner and stays cancellable through its
    /// <see cref="RunLease"/>. Same preconditions as <see cref="Acquire"/>.
    /// </summary>
    public void ClaimWithoutLease(RunLease run)
    {
        RequireLiveRun(run, "claim without lease");
        EndLiveLease(run.Entity.ObjectId, PhaseAwaitResult.Preempted);
    }

    /// <summary>
    /// True when <paramref name="run"/> is still the pawn's current run of the current generation:
    /// a newer run or a despawn/respawn makes it false. The one fact a run's exit asks before it
    /// resets the pawn's speed. A run that was cancelled (stun, sit) still owns the track.
    /// </summary>
    public bool IsTrackOwnedBy(RunLease run)
    {
        return run != null && TryGetRun(run.Entity, out RunLease current) && ReferenceEquals(current, run);
    }

    /// <summary>Finishes <paramref name="lease"/> as Completed. A lease that is not live is a no-op (false).</summary>
    public bool Complete(TrackLease lease) => End(lease, PhaseAwaitResult.Completed);

    /// <summary>Ends <paramref name="lease"/> as Cancelled. A lease that is not live is a no-op (false).</summary>
    public bool Cancel(TrackLease lease) => End(lease, PhaseAwaitResult.Cancelled);

    /// <summary>
    /// Cancels the pawn generation's current run — whether a phase is playing or the run is between
    /// phases — and the phase on its track. Stale handle, or nothing live: no-op (false).
    /// </summary>
    public bool Cancel(EntityHandle entity)
    {
        if (!IsCurrent(entity))
            return false;
        bool runEnded = _runs.TryGetValue(entity.ObjectId, out RunLease run) &&
                        run.Entity.Equals(entity) &&
                        run.TryEnd(PhaseAwaitResult.Cancelled);
        bool phaseEnded = EndLiveLease(entity.ObjectId, PhaseAwaitResult.Cancelled);
        return runEnded || phaseEnded;
    }

    /// <summary>Ends <paramref name="lease"/> as Preempted. Not live: no-op (false).</summary>
    public bool Preempt(TrackLease lease) => End(lease, PhaseAwaitResult.Preempted);

    /// <summary>
    /// The lease holder gives the track back after its await settled (or its preparation threw).
    /// Idempotent: a lease that is no longer live is a no-op.
    /// </summary>
    public bool Release(TrackLease lease)
    {
        if (!IsLiveLease(lease))
            return false;

        _live.Remove(lease.Entity.ObjectId);
        return true;
    }

    /// <summary>
    /// The pawn generation <paramref name="expected"/> is gone: its run and live phase end Cancelled
    /// and it can no longer acquire. Idempotent; a stale handle (late teardown of an older generation
    /// after a newer Register) or an unregistered/never-registered pawn is a no-op (false).
    /// State is dropped before the awaiting run resumes.
    /// </summary>
    public bool Unregister(EntityHandle expected)
    {
        if (!IsCurrent(expected))
            return false;

        int objectId = expected.ObjectId;
        GenerationState state = _generation[objectId];
        state.IsRegistered = false;
        _generation[objectId] = state;

        _subscribed.Remove(expected);
        _unclaimedEnter.Remove(objectId);
        if (_runs.TryGetValue(objectId, out RunLease run))
        {
            _runs.Remove(objectId);
            run.TryEnd(PhaseAwaitResult.Cancelled);
        }

        EndLiveLease(objectId, PhaseAwaitResult.Cancelled);
        return true;
    }

    /// <summary>True when this pawn generation's model is already subscribed to finish events.</summary>
    public bool IsSubscribed(EntityHandle entity) => _subscribed.Contains(entity);

    /// <summary>Records a subscription that has actually been made (call after subscribing).</summary>
    public void MarkSubscribed(EntityHandle entity)
    {
        RequireCurrent(entity, "mark subscribed");
        _subscribed.Add(entity);
    }

    void RequireCurrent(EntityHandle entity, string what)
    {
        if (!IsCurrent(entity))
            throw new InvalidOperationException("[TrackOwner] " + what + " on a stale or unregistered pawn " + entity);
    }

    void RequireLiveRun(RunLease run, string what)
    {
        if (run == null)
            throw new ArgumentNullException(nameof(run), "[TrackOwner] " + what + " without a run");
        RequireCurrent(run.Entity, what + " " + run);
        if (!run.IsLive || !_runs.TryGetValue(run.Entity.ObjectId, out RunLease current) || !ReferenceEquals(current, run))
            throw new InvalidOperationException("[TrackOwner] " + what + " on a run that is not live: " + run);
    }

    bool EndLiveLease(int objectId, PhaseAwaitResult result)
    {
        return _live.TryGetValue(objectId, out TrackLease lease) && End(lease, result);
    }

    bool IsLiveLease(TrackLease lease)
    {
        return lease != null &&
               _live.TryGetValue(lease.Entity.ObjectId, out TrackLease live) &&
               ReferenceEquals(live, lease);
    }

    bool End(TrackLease lease, PhaseAwaitResult result)
    {
        if (!IsLiveLease(lease))
            return false;

        _live.Remove(lease.Entity.ObjectId);
        lease.Tcs.TrySetResult(result);
        return true;
    }
}
