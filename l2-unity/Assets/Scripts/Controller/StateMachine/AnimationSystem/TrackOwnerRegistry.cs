using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// One pawn as the animation track knows it: the network objectId plus the registration generation.
/// A despawn/respawn with the same objectId gets a new generation, so a handle (and any lease taken
/// through it) from the old pawn never matches the new one.
/// </summary>
public readonly struct EntityHandle : IEquatable<EntityHandle>
{
    public readonly int ObjectId;
    public readonly int Generation;

    public EntityHandle(int objectId, int generation)
    {
        ObjectId = objectId;
        Generation = generation;
    }

    public bool Equals(EntityHandle other) => ObjectId == other.ObjectId && Generation == other.Generation;
    public override bool Equals(object obj) => obj is EntityHandle other && Equals(other);
    public override int GetHashCode() => (ObjectId * 397) ^ Generation;
    public override string ToString() => "objectId=" + ObjectId + " gen=" + Generation;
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

    public override string ToString() =>
        "lease=" + LeaseId + " run=" + RunId + " phase=" + PhaseId + " " + Entity + " expect=" + ExpectedFinishName;
}

/// <summary>
/// Single owner of "who holds a pawn's animation track". Replaces the per-objectId TCS map, the
/// expected-finish-name map and the subscribed set that used to live apart in the animation managers.
/// Every mutation names a lease or an <see cref="EntityHandle"/>; stale ones are no-ops, so a
/// late callback from a preempted/cancelled run or a despawned pawn can never touch the current one.
/// </summary>
public sealed class TrackOwnerRegistry
{
    readonly Dictionary<int, int> _generation = new Dictionary<int, int>();
    readonly Dictionary<int, TrackLease> _live = new Dictionary<int, TrackLease>();
    readonly HashSet<EntityHandle> _subscribed = new HashSet<EntityHandle>();
    readonly Dictionary<EntityHandle, long> _ownerRun = new Dictionary<EntityHandle, long>();
    long _nextLeaseId;

    /// <summary>
    /// Registers the pawn. A pawn that is already registered keeps its generation (controller
    /// re-bind on the same pawn); after <see cref="Unregister"/> the next register is a new generation.
    /// </summary>
    public EntityHandle Register(int objectId)
    {
        _generation.TryGetValue(objectId, out int gen);
        if (gen > 0)
            return new EntityHandle(objectId, gen);
        gen = -gen + 1;
        _generation[objectId] = gen;
        return new EntityHandle(objectId, gen);
    }

    /// <summary>The current pawn generation, or false when the objectId is not registered.</summary>
    public bool TryGetHandle(int objectId, out EntityHandle handle)
    {
        if (_generation.TryGetValue(objectId, out int gen) && gen > 0)
        {
            handle = new EntityHandle(objectId, gen);
            return true;
        }

        handle = default;
        return false;
    }

    public bool IsCurrent(EntityHandle handle) =>
        _generation.TryGetValue(handle.ObjectId, out int gen) && gen == handle.Generation;

    /// <summary>
    /// Takes the track for a new phase. The new lease is published before the previous holder is
    /// told <see cref="PhaseAwaitResult.Preempted"/>, so a preempted run's exit already sees the
    /// newer owner. Throws for a stale handle: playing on a pawn that is gone is a caller bug.
    /// </summary>
    public TrackLease Acquire(EntityHandle entity, long runId, int phaseId, string expectedFinishName)
    {
        if (!IsCurrent(entity))
        {
            throw new InvalidOperationException(
                "[TrackOwner] acquire on a stale or unregistered pawn " + entity +
                " run=" + runId + " phase=" + phaseId + " expect=" + expectedFinishName);
        }

        var lease = new TrackLease(entity, runId, phaseId, ++_nextLeaseId, expectedFinishName);
        _live.TryGetValue(entity.ObjectId, out TrackLease previous);
        _live[entity.ObjectId] = lease;
        _ownerRun[entity] = runId;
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

    public bool HasLive(int objectId) => _live.ContainsKey(objectId);

    /// <summary>
    /// Run <paramref name="runId"/> takes the track for a phase that plays nothing (an unplayable
    /// take): the phase it supersedes ends Preempted and the run becomes the track's owner without a
    /// lease. Stale handle: throws, like <see cref="Acquire"/>.
    /// </summary>
    public void ClaimWithoutLease(EntityHandle entity, long runId)
    {
        if (!IsCurrent(entity))
        {
            throw new InvalidOperationException(
                "[TrackOwner] claim on a stale or unregistered pawn " + entity + " run=" + runId);
        }

        _live.TryGetValue(entity.ObjectId, out TrackLease previous);
        _live.Remove(entity.ObjectId);
        _ownerRun[entity] = runId;
        previous?.Tcs.TrySetResult(PhaseAwaitResult.Preempted);
    }

    /// <summary>
    /// True when run <paramref name="runId"/> was the last to take this pawn's track (lease or claim)
    /// and the pawn is still the same generation. A newer run that took the track, or a despawn,
    /// makes it false — the one fact a run's exit asks before it resets the pawn's speed.
    /// </summary>
    public bool IsTrackOwnedBy(int objectId, long runId)
    {
        return TryGetHandle(objectId, out EntityHandle entity) &&
               _ownerRun.TryGetValue(entity, out long owner) &&
               owner == runId;
    }

    /// <summary>Finishes <paramref name="lease"/> as Completed. A lease that is not live is a no-op (false).</summary>
    public bool Complete(TrackLease lease) => End(lease, PhaseAwaitResult.Completed);

    /// <summary>Ends <paramref name="lease"/> as Cancelled. A lease that is not live is a no-op (false).</summary>
    public bool Cancel(TrackLease lease) => End(lease, PhaseAwaitResult.Cancelled);

    /// <summary>Cancels whatever phase the pawn generation holds. Stale handle or empty track: no-op (false).</summary>
    public bool Cancel(EntityHandle entity)
    {
        return TryGetLive(entity, out TrackLease lease) && End(lease, PhaseAwaitResult.Cancelled);
    }

    /// <summary>
    /// Ends <paramref name="lease"/> as Preempted without a successor (an unplayable phase took the
    /// track and plays nothing). Not live: no-op (false).
    /// </summary>
    public bool Preempt(TrackLease lease) => End(lease, PhaseAwaitResult.Preempted);

    /// <summary>
    /// The lease holder gives the track back after its await settled. Idempotent: a lease that is
    /// no longer live (already completed, preempted, cancelled, or released) is a no-op.
    /// </summary>
    public bool Release(TrackLease lease)
    {
        if (!IsLiveLease(lease))
            return false;

        _live.Remove(lease.Entity.ObjectId);
        return true;
    }

    /// <summary>
    /// The pawn is gone: its live phase ends Cancelled and its generation can no longer acquire.
    /// State is dropped before the awaiting run resumes.
    /// </summary>
    public void Unregister(int objectId)
    {
        _live.TryGetValue(objectId, out TrackLease pending);
        _live.Remove(objectId);
        _subscribed.RemoveWhere(h => h.ObjectId == objectId);
        if (_generation.TryGetValue(objectId, out int liveGen) && liveGen > 0)
            _ownerRun.Remove(new EntityHandle(objectId, liveGen));
        if (_generation.TryGetValue(objectId, out int gen))
            _generation[objectId] = -gen; // keeps the counter; negative = not registered
        pending?.Tcs.TrySetResult(PhaseAwaitResult.Cancelled);
    }

    /// <summary>True the first time a pawn generation is marked subscribed to finish events.</summary>
    public bool MarkSubscribed(EntityHandle entity) => _subscribed.Add(entity);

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
