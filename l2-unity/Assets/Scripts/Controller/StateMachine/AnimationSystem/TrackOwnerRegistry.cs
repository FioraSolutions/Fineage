using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Identity of one playback: the pawn generation plus the lease it was started under. A playable /
/// state machine behaviour captures it when the phase starts and hands it back with its finish, so a
/// duplicate finish of an earlier phase (even with the same clip name) or a finish from an older
/// generation's model can only match the lease it was started for.
/// </summary>
public readonly struct PhaseToken
{
    public readonly EntityHandle Entity;
    /// <summary>The run's track lease a playable was started under (CastClipPlayable); 0 for a state enter token.</summary>
    public readonly long LeaseId;
    /// <summary>The plan phase of that run the playable was started for (-1 for a state enter token).</summary>
    public readonly int PhaseId;
    /// <summary>The pawn's state-enter ordinal an animator state behaviour recorded in OnStateEnter; 0 for a lease token.</summary>
    public readonly long EnterOrdinal;

    public PhaseToken(EntityHandle entity, long leaseId, int phaseId, long enterOrdinal)
    {
        Entity = entity;
        LeaseId = leaseId;
        PhaseId = phaseId;
        EnterOrdinal = enterOrdinal;
    }

    /// <summary>Names exactly one playback: a phase of a run's lease, or one state enter.</summary>
    public bool IsValid => Entity.Generation > 0 && ((LeaseId > 0 && PhaseId >= 0) || EnterOrdinal > 0);

    /// <summary>
    /// True when both tokens name the same playback: same pawn generation, same run lease AND same phase (or the same
    /// state enter). Every phase of one run shares the run's lease, so the phase is what tells two of them apart.
    /// </summary>
    public bool SamePlayback(in PhaseToken other) =>
        Entity.Equals(other.Entity) && LeaseId == other.LeaseId && PhaseId == other.PhaseId && EnterOrdinal == other.EnterOrdinal;

    public override string ToString() => Entity + " lease=" + LeaseId + " phase=" + PhaseId + " enter=" + EnterOrdinal;
}

/// <summary>
/// The one presentation lease of a skill run on a pawn's animation track (#2226 step 5b): taken once by
/// <see cref="TrackOwnerRegistry.BeginRun"/> before the first phase and held until the run ends (its own exit, a newer
/// run, a cancel, a despawn). START / RELEASE / SHOT / RECOVERY phases play under it and never re-acquire: a phase is
/// <see cref="TrackPhase"/> (<see cref="TrackOwnerRegistry.BeginPhase"/>), and a late callback is cut by
/// RunId + PhaseId + LeaseId.
/// </summary>
public sealed class AnimationTrackLease
{
    public readonly EntityHandle Entity;
    public readonly long RunId;
    public readonly long LeaseId;

    internal AnimationTrackLease(EntityHandle entity, long runId, long leaseId)
    {
        Entity = entity;
        RunId = runId;
        LeaseId = leaseId;
    }

    public override string ToString() => "trackLease=" + LeaseId + " run=" + RunId + " " + Entity;
}

/// <summary>
/// One phase played under a run's <see cref="AnimationTrackLease"/>. Issued by <see cref="TrackOwnerRegistry.BeginPhase"/>;
/// every completion, cancel or release names the phase, and a phase that is no longer the track's current one
/// (the run moved on, was preempted/cancelled, or the pawn is an older generation) is a no-op.
/// </summary>
public sealed class TrackPhase
{
    public readonly AnimationTrackLease Lease;
    public readonly EntityHandle Entity;
    public readonly long RunId;
    public readonly int PhaseId;
    /// <summary>The run's lease id: the same for every phase of the run.</summary>
    public readonly long LeaseId;
    public readonly string ExpectedFinishName;
    internal readonly TaskCompletionSource<PhaseAwaitResult> Tcs;

    /// <summary>The state enter bound to this phase (0 until one is bound). Only a finish carrying this
    /// ordinal can complete the phase through the state-behaviour path.</summary>
    public long EnterOrdinal { get; internal set; }

    internal TrackPhase(AnimationTrackLease lease, int phaseId, string expectedFinishName)
    {
        Lease = lease;
        Entity = lease.Entity;
        RunId = lease.RunId;
        PhaseId = phaseId;
        LeaseId = lease.LeaseId;
        ExpectedFinishName = expectedFinishName;
        // Continuations never run inline inside Complete/Cancel: the registry is consistent before
        // any awaiting run resumes (#2152 P1.2).
        Tcs = new TaskCompletionSource<PhaseAwaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task<PhaseAwaitResult> Task => Tcs.Task;

    public PhaseToken Token => new PhaseToken(Entity, LeaseId, PhaseId, 0);

    public override string ToString() =>
        "trackLease=" + LeaseId + " run=" + RunId + " phase=" + PhaseId + " " + Entity + " expect=" + ExpectedFinishName;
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

    /// <summary>
    /// The run of this pawn this one replaced in <see cref="TrackOwnerRegistry.BeginRun"/> (0 = none). The cast channel
    /// of that run may be taken over by this run and by no other (<see cref="AnimChannel.Claim"/>).
    /// </summary>
    public readonly long PreemptedRunId;

    internal RunLease(EntityHandle entity, long runId, long preemptedRunId, long trackLeaseId)
    {
        Entity = entity;
        RunId = runId;
        PreemptedRunId = preemptedRunId;
        Track = new AnimationTrackLease(entity, runId, trackLeaseId);
    }

    /// <summary>The run's one track lease, taken with the run (<see cref="TrackOwnerRegistry.BeginRun"/>).</summary>
    public readonly AnimationTrackLease Track;

    /// <summary>The last plan phase begun or skipped under <see cref="Track"/> (-1 before the first).</summary>
    internal int LastPhaseId { get; set; } = -1;

    /// <summary>
    /// The phase whose plan speed the pawn plays at (#2178): the last phase begun or skipped, and phase 0 from the moment
    /// the plan is handed over. Unlike the live phase lease, which ends with its phase, the cursor holds the last phase
    /// until the next one starts, so a live run with its plan always has a current phase. -1 only before the plan.
    /// </summary>
    internal int PhaseCursor { get; set; } = -1;

    /// <summary>Null while the run may play its next phase; otherwise how the run was ended from outside.</summary>
    /// <summary>
    /// The plan this run plays (#2178), handed over once by the runner before the first phase: the only place the
    /// animation layer reads a phase speed from. Null until the runner set it.
    /// </summary>
    public SkillExecutionPlan Plan { get; internal set; }

    public PhaseAwaitResult? EndedBy { get; private set; }

    /// <summary>
    /// When this run expires on the animation clock (<see cref="IAnimationManager.Clock"/>): armed once with the plan
    /// (<c>AnimationManager.SetRunPlan</c>: now + <see cref="SkillExecutionPlan.RunDeadlineSeconds"/>). Never before the plan.
    /// </summary>
    internal float DeadlineAt { get; set; } = float.PositiveInfinity;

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
    readonly Dictionary<int, TrackPhase> _live = new Dictionary<int, TrackPhase>();
    readonly Dictionary<int, RunLease> _runs = new Dictionary<int, RunLease>();
    readonly HashSet<EntityHandle> _subscribed = new HashSet<EntityHandle>();
    long _nextLeaseId;
    long _nextEnterOrdinal;
    /// <summary>
    /// Per objectId: state enters no phase has claimed yet (an enter that arrives before its phase's
    /// Acquire — exit-time transition — or whose state no live phase expects). One entry per state name
    /// (the newest enter of that state), so an enter of another state never replaces it and the set is
    /// bounded by the number of SpAtk states. Every entry that leaves this set without binding to a
    /// phase is reported (<see cref="DiscardUnclaimed"/>): an enter is never dropped silently.
    /// </summary>
    readonly Dictionary<int, List<(long Ordinal, string StateName)>> _unclaimedEnter =
        new Dictionary<int, List<(long Ordinal, string StateName)>>();

    /// <summary>
    /// Reports and forgets unclaimed enters of <paramref name="objectId"/>. Used for the enters that
    /// cannot belong to the phase/run being started (they are stale: their pawn's earlier run ended or
    /// was preempted) and for a pawn that is gone. <paramref name="keepOrdinal"/> (0 = none) is the
    /// entry that was bound and is not reported.
    /// </summary>
    void DiscardUnclaimed(int objectId, string reason, string context, long keepOrdinal = 0)
    {
        if (!_unclaimedEnter.TryGetValue(objectId, out var entries))
            return;

        _unclaimedEnter.Remove(objectId);
        foreach (var entry in entries)
        {
            if (entry.Ordinal == keepOrdinal)
                continue;
            Debug.LogWarning(
                "[TrackOwner] state enter discarded: objectId=" + objectId + " state=" + entry.StateName +
                " enter=" + entry.Ordinal + " reason=" + reason + " " + context);
        }
    }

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
        // Read BEFORE DiscardUnclaimed: it only drops unclaimed state enters (_unclaimedEnter) and never touches _runs, so `previous`
        // is the run this one replaces either way; reading it first makes that ordering explicit.
        _runs.TryGetValue(entity.ObjectId, out RunLease previous);
        var run = new RunLease(entity, runId, previous != null ? previous.RunId : 0, ++_nextLeaseId);
        // A run's first phase is triggered after its own Acquire, and BeginRun → Acquire is one
        // synchronous step (the runner plays the first phase without an await before Acquire), so no
        // animator update can enter this run's first state before it. An enter still waiting here
        // belongs to an earlier run of this pawn (its exit-time transition after that run ended or was
        // cancelled): it is stale, and is reported, not dropped silently.
        DiscardUnclaimed(entity.ObjectId, "stale at begin of run", "run=" + runId + " " + entity);
        _runs[entity.ObjectId] = run;
        if (previous != null && previous.TryEnd(PhaseAwaitResult.Preempted))
            EndLiveLease(entity.ObjectId, PhaseAwaitResult.Preempted);
        return run;
    }

    /// <summary>Hands the run its plan, once, before its first phase. A second hand-over is a caller bug.</summary>
    public void SetRunPlan(RunLease run, SkillExecutionPlan plan)
    {
        RequireLiveRun(run, "set plan");
        if (plan == null)
            throw new ArgumentNullException(nameof(plan), "[TrackOwner] run=" + run.RunId + " plan");
        plan.RequireRunnableOn(run.Entity.ObjectId, run.Entity);
        if (run.Plan != null)
            throw new InvalidOperationException("[TrackOwner] run=" + run.RunId + " already has its plan: " + run.Plan);
        run.Plan = plan;
        run.PhaseCursor = plan.Phases.Count > 0 ? 0 : -1;
    }

    RunPhaseSpeedStatus LiveRunWithPlan(int objectId, out RunLease run)
    {
        run = null;
        if (!TryGetHandle(objectId, out EntityHandle entity) || !TryGetRun(entity, out run) || !run.IsLive)
            return RunPhaseSpeedStatus.NoLiveRun;
        return run.Plan == null ? RunPhaseSpeedStatus.RunWithoutPlan : RunPhaseSpeedStatus.Found;
    }

    /// <summary>The plan phase the pawn's live run is playing now (its live phase lease names the plan phase).</summary>
    public RunPhaseSpeedStatus TryGetLivePhase(int objectId, out SkillPlanPhase phase)
    {
        phase = default;
        RunPhaseSpeedStatus status = LiveRunWithPlan(objectId, out RunLease run);
        if (status != RunPhaseSpeedStatus.Found)
            return status;
        if (!_live.TryGetValue(objectId, out TrackPhase lease) || lease.RunId != run.RunId ||
            lease.PhaseId < 0 || lease.PhaseId >= run.Plan.Phases.Count)
            return RunPhaseSpeedStatus.NoLivePhase;
        phase = run.Plan.Phases[lease.PhaseId];
        return RunPhaseSpeedStatus.Found;
    }

    /// <summary>How many phases the pawn's live run plan has.</summary>
    public RunPhaseSpeedStatus TryGetLivePlanPhaseCount(int objectId, out int phaseCount)
    {
        phaseCount = 0;
        RunPhaseSpeedStatus status = LiveRunWithPlan(objectId, out RunLease run);
        if (status != RunPhaseSpeedStatus.Found)
            return status;
        phaseCount = run.Plan.Phases.Count;
        return RunPhaseSpeedStatus.Found;
    }

    /// <summary>
    /// The plan phase at the pawn's live run phase cursor (#2178): always a phase while the run is live and has its plan
    /// and the plan has phases. NoLivePhase only for a live run whose plan has no phases at all.
    /// </summary>
    public RunPhaseSpeedStatus TryGetRunCursorPhase(int objectId, out SkillPlanPhase phase)
    {
        phase = default;
        RunPhaseSpeedStatus status = LiveRunWithPlan(objectId, out RunLease run);
        if (status != RunPhaseSpeedStatus.Found)
            return status;
        if (run.PhaseCursor < 0 || run.PhaseCursor >= run.Plan.Phases.Count)
            return RunPhaseSpeedStatus.NoLivePhase;
        phase = run.Plan.Phases[run.PhaseCursor];
        return RunPhaseSpeedStatus.Found;
    }

    /// <summary>The speed of <paramref name="stateIndex"/> in the plan of the pawn's live run.</summary>
    public RunPhaseSpeedStatus TryGetRunStateSpeed(int objectId, int stateIndex, out float speed)
    {
        speed = 0f;
        RunPhaseSpeedStatus status = LiveRunWithPlan(objectId, out RunLease run);
        if (status != RunPhaseSpeedStatus.Found)
            return status;
        speed = run.Plan.PhaseSpeeds.ForState(stateIndex);
        return RunPhaseSpeedStatus.Found;
    }

    /// <summary>
    /// The wall seconds (#2178) of cast state <paramref name="stateIndex"/> in the plan of the pawn's live run
    /// (<see cref="CastPhaseTiming.WallSecondsOf"/>): the one source of the phase wall the magic state behaviour ends on.
    /// </summary>
    public RunPhaseSpeedStatus TryGetRunStateWall(int objectId, int stateIndex, out float wallSeconds)
    {
        wallSeconds = 0f;
        RunPhaseSpeedStatus status = LiveRunWithPlan(objectId, out RunLease run);
        if (status != RunPhaseSpeedStatus.Found)
            return status;
        wallSeconds = run.Plan.Timing.Cast.WallSecondsOf(stateIndex);
        return RunPhaseSpeedStatus.Found;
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
    /// Plays phase <paramref name="phaseId"/> of <paramref name="run"/> under the run's own track lease (no new lease:
    /// the run took it once in <see cref="BeginRun"/>). The run must be the pawn's current live run of the current
    /// generation, and phases advance: a phase id not above the last one begun is a caller bug and throws (the runner
    /// checks <see cref="RunLease.IsLive"/> before every phase, synchronously before this call).
    /// </summary>
    public TrackPhase BeginPhase(RunLease run, int phaseId, string expectedFinishName)
    {
        RequireLiveRun(run, "begin phase=" + phaseId + " expect=" + expectedFinishName);
        RequireNextPhase(run, phaseId);
        var lease = new TrackPhase(run.Track, phaseId, expectedFinishName);
        _live.TryGetValue(run.Entity.ObjectId, out TrackPhase previous);
        _live[run.Entity.ObjectId] = lease;
        // The state may already have been entered (exit-time transition) before this Acquire.
        // Only an enter of this phase's own state (name match) is taken; any other is stale.
        // Of those, the newest enter of this phase's own state (name match) binds; every other one
        // (another state, or an older enter of the same state) is stale and reported. An enter of a
        // different state never hides the matching one: they are kept side by side.
        if (_unclaimedEnter.TryGetValue(run.Entity.ObjectId, out var waiting))
        {
            long bound = 0;
            foreach (var entry in waiting)
            {
                if (entry.Ordinal > bound && FinishNameMatches(entry.StateName, expectedFinishName))
                    bound = entry.Ordinal;
            }

            lease.EnterOrdinal = bound;
            DiscardUnclaimed(
                run.Entity.ObjectId, "not the state of the acquired phase (expected " + expectedFinishName + ")",
                "run=" + run.RunId + " phase=" + phaseId + " " + run.Entity, bound);
        }
        previous?.Tcs.TrySetResult(PhaseAwaitResult.Preempted);
        return lease;
    }

    /// <summary>The lease currently holding the pawn's track, if any.</summary>
    public bool TryGetLive(EntityHandle entity, out TrackPhase lease)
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
    public bool TryGetLive(PhaseToken token, out TrackPhase lease)
    {
        if (token.IsValid && TryGetLive(token.Entity, out lease))
        {
            if (token.LeaseId > 0
                    ? lease.LeaseId == token.LeaseId && lease.PhaseId == token.PhaseId
                    : lease.EnterOrdinal == token.EnterOrdinal)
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
        if (TryGetLive(entity, out TrackPhase live) && FinishNameMatches(stateName, live.ExpectedFinishName))
        {
            // Enters waiting for the NEXT phase (exit-time transition ahead of this phase's finish)
            // stay waiting: binding the live phase must not cost them their claim.
            live.EnterOrdinal = ordinal;
        }
        else
        {
            AddUnclaimed(entity, ordinal, stateName);
        }

        return new PhaseToken(entity, 0, -1, ordinal);
    }

    void AddUnclaimed(EntityHandle entity, long ordinal, string stateName)
    {
        if (!_unclaimedEnter.TryGetValue(entity.ObjectId, out var entries))
        {
            entries = new List<(long Ordinal, string StateName)>();
            _unclaimedEnter[entity.ObjectId] = entries;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (!string.Equals(entries[i].StateName, stateName, StringComparison.Ordinal))
                continue;
            Debug.LogWarning(
                "[TrackOwner] state enter discarded: objectId=" + entity.ObjectId + " state=" + stateName +
                " enter=" + entries[i].Ordinal + " reason=superseded by a newer enter of the same state (enter=" +
                ordinal + ") " + entity);
            entries[i] = (ordinal, stateName);
            return;
        }

        entries.Add((ordinal, stateName));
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
    /// <see cref="RunLease"/>. Same preconditions as <see cref="BeginPhase"/>.
    /// </summary>
    public void SkipPhase(RunLease run, int phaseId)
    {
        RequireLiveRun(run, "skip phase=" + phaseId);
        RequireNextPhase(run, phaseId);
        EndLiveLease(run.Entity.ObjectId, PhaseAwaitResult.Preempted);
    }

    static void RequireNextPhase(RunLease run, int phaseId)
    {
        if (phaseId <= run.LastPhaseId)
            throw new InvalidOperationException(
                "[TrackOwner] phase=" + phaseId + " of " + run + " after phase=" + run.LastPhaseId +
                " (phases of one run only advance under its one track lease)");
        run.LastPhaseId = phaseId;
        run.PhaseCursor = phaseId;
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
    public bool Complete(TrackPhase lease) => End(lease, PhaseAwaitResult.Completed);

    /// <summary>Ends <paramref name="lease"/> as Cancelled. A lease that is not live is a no-op (false).</summary>
    public bool Cancel(TrackPhase lease) => End(lease, PhaseAwaitResult.Cancelled);

    /// <summary>
    /// Cancels the pawn generation's current run — whether a phase is playing or the run is between
    /// phases — and the phase on its track. Stale handle, or nothing live: no-op (false).
    /// </summary>
    public bool Cancel(EntityHandle entity, PhaseAwaitResult cause)
    {
        if (cause != PhaseAwaitResult.Cancelled && cause != PhaseAwaitResult.Dead && cause != PhaseAwaitResult.Moved)
            throw new ArgumentOutOfRangeException(nameof(cause), cause,
                "[TrackOwner] an outside end of " + entity + " is Cancelled, Dead, or Moved (Preempted is BeginRun's, Completed the phase's)");
        if (!IsCurrent(entity))
            return false;
        bool runEnded = _runs.TryGetValue(entity.ObjectId, out RunLease run) &&
                        run.Entity.Equals(entity) &&
                        run.TryEnd(cause);
        bool phaseEnded = EndLiveLease(entity.ObjectId, cause);
        return runEnded || phaseEnded;
    }

    /// <summary>
    /// The run watchdog's end (#2226 5b S4): <paramref name="run"/>, still the pawn's live current run, has reached its
    /// deadline at <paramref name="now"/> (same clock as the phase awaits). It ends once as
    /// <see cref="PhaseAwaitResult.Expired"/> together with its own live phase; only the track is released — the cast lease
    /// and the hold are the run's exit's and the server's. Before the deadline, stale, or already ended: no-op (false).
    /// </summary>
    public bool Expire(RunLease run, float now)
    {
        if (run == null || !run.IsLive || now < run.DeadlineAt)
            return false;
        if (!_runs.TryGetValue(run.Entity.ObjectId, out RunLease current) || !ReferenceEquals(current, run))
            return false;
        run.TryEnd(PhaseAwaitResult.Expired);
        if (_live.TryGetValue(run.Entity.ObjectId, out TrackPhase lease) && ReferenceEquals(lease.Lease, run.Track))
            End(lease, PhaseAwaitResult.Expired);
        return true;
    }

    /// <summary>
    /// The lease holder gives the track back after its await settled (or its preparation threw).
    /// Idempotent: a lease that is no longer live is a no-op.
    /// </summary>
    public bool Release(TrackPhase lease)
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
        DiscardUnclaimed(objectId, "pawn unregistered", expected.ToString());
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
        return _live.TryGetValue(objectId, out TrackPhase lease) && End(lease, result);
    }

    bool IsLiveLease(TrackPhase lease)
    {
        return lease != null &&
               _live.TryGetValue(lease.Entity.ObjectId, out TrackPhase live) &&
               ReferenceEquals(live, lease);
    }

    bool End(TrackPhase lease, PhaseAwaitResult result)
    {
        if (!IsLiveLease(lease))
            return false;

        _live.Remove(lease.Entity.ObjectId);
        lease.Tcs.TrySetResult(result);
        return true;
    }
}
