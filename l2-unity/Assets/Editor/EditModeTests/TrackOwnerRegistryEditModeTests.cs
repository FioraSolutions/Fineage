using System;
using NUnit.Framework;

/// <summary>
/// Step 2 of the skill flow (#2152 follow-up): one <see cref="TrackOwnerRegistry"/> owns every pawn's
/// animation track. Before it, the per-objectId TCS map, the expected-finish-name map and the
/// subscribed set had no notion of which run/phase or which pawn generation an await belonged to,
/// so any late callback keyed by objectId alone hit whatever was there now. These tests drive the
/// registry the managers use in production (Acquire / Complete / Cancel / Release / Unregister).
/// </summary>
public sealed class TrackOwnerRegistryEditModeTests
{
    const int Local = 910001;
    const int Remote = 910002;

    TrackOwnerRegistry _tracks;
    EntityHandle _local;
    EntityHandle _remote;

    [SetUp]
    public void SetUp()
    {
        _tracks = new TrackOwnerRegistry();
        _local = _tracks.Register(Local);
        _remote = _tracks.Register(Remote);
    }

    [Test]
    public void Stale_phase_callback_does_not_complete_next_phase()
    {
        TrackLease phase1 = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(phase1), "phase 1 finishes");
        _tracks.Release(phase1);

        TrackLease phase2 = _tracks.Acquire(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsFalse(_tracks.Complete(phase1), "a second finish for phase 1 arrives late");

        Assert.IsFalse(phase2.Task.IsCompleted, "the late phase-1 callback must not complete phase 2");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackLease live) && ReferenceEquals(live, phase2));
    }

    [Test]
    public void Preempted_run_cannot_release_new_run_lease()
    {
        TrackLease runA = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease runB = _tracks.Acquire(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.AreEqual(PhaseAwaitResult.Preempted, runA.Task.Result, "A is told Preempted");
        Assert.IsFalse(_tracks.Release(runA), "A's exit releases only A's own lease");
        Assert.IsFalse(_tracks.Cancel(runA), "nor can A cancel through its stale lease");

        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackLease live) && ReferenceEquals(live, runB),
            "B still holds the track");
        Assert.IsFalse(runB.Task.IsCompleted);
    }

    [Test]
    public void Cancelled_run_cannot_mutate_replacement_pawn()
    {
        TrackLease oldPawnRun = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        _tracks.Unregister(Local);
        Assert.AreEqual(PhaseAwaitResult.Cancelled, oldPawnRun.Task.Result, "despawn cancels the old pawn's run");

        EntityHandle respawned = _tracks.Register(Local);
        TrackLease newPawnRun = _tracks.Acquire(respawned, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsFalse(_tracks.Cancel(oldPawnRun), "old lease");
        Assert.IsFalse(_tracks.Release(oldPawnRun), "old lease release");
        Assert.IsFalse(_tracks.Cancel(_local), "old generation handle");
        Assert.IsFalse(newPawnRun.Task.IsCompleted, "the replacement pawn's run is untouched");
    }

    [Test]
    public void Cancel_during_preempt_callback_does_not_miss_new_run()
    {
        TrackLease runA = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease runB = _tracks.Acquire(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

        // A's preempt result is set only after B is published, so a cancel issued while A's exit
        // runs finds B as the live phase and ends it — it cannot fall into a gap with no owner.
        Assert.AreEqual(PhaseAwaitResult.Preempted, runA.Task.Result);
        Assert.IsTrue(_tracks.Cancel(_local), "the cancel finds the new run");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, runB.Task.Result);
        Assert.IsFalse(_tracks.HasLive(Local));
    }

    [Test]
    public void Despawn_respawn_same_object_id_ignores_old_generation()
    {
        EntityHandle first = _local;
        _tracks.Unregister(Local);
        EntityHandle second = _tracks.Register(Local);

        Assert.AreNotEqual(first, second, "respawn is a new generation");
        Assert.IsFalse(_tracks.IsCurrent(first));
        Assert.IsTrue(_tracks.IsCurrent(second));
        Assert.Throws<InvalidOperationException>(
            () => _tracks.Acquire(first, runId: 1, phaseId: 0, "SpAtk08_dual"),
            "a phase for the despawned generation is refused, naming the pawn");

        TrackLease live = _tracks.Acquire(second, runId: 2, phaseId: 0, "SpAtk08_dual");
        Assert.IsFalse(_tracks.TryGetLive(first, out _), "the old handle does not see the new lease");
        Assert.IsTrue(_tracks.TryGetLive(second, out TrackLease seen) && ReferenceEquals(seen, live));
    }

    [Test]
    public void Remote_despawn_cancels_only_remote_run()
    {
        TrackLease local = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease remote = _tracks.Acquire(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        _tracks.Unregister(Remote);

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local run keeps playing");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackLease live) && ReferenceEquals(live, local));
    }

    [Test]
    public void Remote_sit_cancels_remote_track_only()
    {
        TrackLease local = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease remote = _tracks.Acquire(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsTrue(_tracks.Cancel(_remote), "the remote pawn sits: its own track is cancelled");

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local track is not touched");
        Assert.IsTrue(_tracks.HasLive(Local));
    }

    [Test]
    public void Lease_release_is_idempotent()
    {
        TrackLease lease = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(lease));

        Assert.IsFalse(_tracks.Release(lease), "already off the track after completion");
        Assert.IsFalse(_tracks.Release(lease), "second release is a no-op");

        TrackLease held = _tracks.Acquire(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsTrue(_tracks.Release(held), "the holder releases once");
        Assert.IsFalse(_tracks.Release(held), "and the second release is a no-op");
        Assert.IsFalse(_tracks.HasLive(Local));
    }

    [Test]
    public void Run_finish_and_callback_are_exactly_once()
    {
        TrackLease lease = _tracks.Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        int callbacks = 0;
        lease.Task.ContinueWith(_ => System.Threading.Interlocked.Increment(ref callbacks),
            System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously);

        Assert.IsTrue(_tracks.Complete(lease), "first finish completes");
        Assert.IsFalse(_tracks.Complete(lease), "second finish is a no-op");
        Assert.IsFalse(_tracks.Cancel(lease), "a cancel after finish is a no-op");
        _tracks.Unregister(Local);

        Assert.AreEqual(PhaseAwaitResult.Completed, lease.Task.Result, "the result stays Completed");
        lease.Task.ContinueWith(_ => { }).Wait(1000);
        System.Threading.SpinWait.SpinUntil(() => System.Threading.Volatile.Read(ref callbacks) > 0, 1000);
        Assert.AreEqual(1, System.Threading.Volatile.Read(ref callbacks), "the continuation runs once");
        Assert.AreEqual(1, lease.RunId);
        Assert.AreEqual(0, lease.PhaseId);
    }
}
