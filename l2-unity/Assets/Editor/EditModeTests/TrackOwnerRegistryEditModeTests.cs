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

    RunLease Run(EntityHandle entity, long runId)
    {
        return _tracks.TryGetRun(entity, out RunLease run) && run.RunId == runId && run.IsLive
            ? run
            : _tracks.BeginRun(entity, runId);
    }

    TrackLease Acquire(EntityHandle entity, long runId, int phaseId, string expectedFinishName) =>
        _tracks.Acquire(Run(entity, runId), phaseId, expectedFinishName);

    // ---- #2156 review P1.3: generation automaton -------------------------------------------------

    [Test]
    public void Double_unregister_is_idempotent_and_never_revives_the_old_generation()
    {
        Assert.IsTrue(_tracks.Unregister(_local));
        Assert.IsFalse(_tracks.Unregister(_local), "second unregister is a no-op");
        Assert.IsFalse(_tracks.TryGetHandle(Local, out _), "still unregistered (old code: -(-gen) revived it)");
        Assert.IsFalse(_tracks.IsCurrent(_local));
    }

    [Test]
    public void Unregister_of_a_never_registered_pawn_is_a_noop()
    {
        const int Never = 910099;
        Assert.IsFalse(_tracks.Unregister(new EntityHandle(Never, 0)));
        Assert.IsFalse(_tracks.TryGetHandle(Never, out _), "gen 0 never becomes current");
        Assert.IsFalse(_tracks.IsCurrent(new EntityHandle(Never, 0)));
        Assert.IsFalse(_tracks.IsCurrent(default));
    }

    [Test]
    public void Register_unregister_register_is_a_new_generation()
    {
        _tracks.Unregister(_local);
        EntityHandle second = _tracks.Register(Local);
        Assert.AreEqual(_local.Generation + 1, second.Generation);
        Assert.IsTrue(_tracks.IsCurrent(second));
        Assert.IsFalse(_tracks.IsCurrent(_local));
    }

    [Test]
    public void Late_unregister_of_the_old_generation_after_a_new_register_is_a_noop()
    {
        _tracks.Unregister(_local);
        EntityHandle second = _tracks.Register(Local);
        TrackLease live = Acquire(second, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsFalse(_tracks.Unregister(_local), "the old pawn's late teardown");
        Assert.IsTrue(_tracks.IsCurrent(second));
        Assert.IsFalse(live.Task.IsCompleted, "the new pawn's phase is untouched");
    }

    [Test]
    public void Acquire_or_begin_run_with_a_default_handle_throws()
    {
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginRun(default, 1));
        Assert.Throws<ArgumentNullException>(() => _tracks.Acquire(null, 0, "SpAtk08_dual"));
    }

    [Test]
    public void Re_register_of_a_live_pawn_retires_the_old_generation()
    {
        TrackLease old = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        _tracks.MarkSubscribed(_local);
        EntityHandle replaced = _tracks.Register(Local);

        Assert.AreNotEqual(_local, replaced, "a new model is a new generation");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, old.Task.Result, "the old model's phase ends");
        Assert.IsFalse(_tracks.IsSubscribed(replaced), "the new model subscribes afresh");
        Assert.IsFalse(_tracks.IsSubscribed(_local), "the old subscription is dropped");
    }

    // ---- #2156 review P1.1: run-level lease ------------------------------------------------------

    [Test]
    public void Cancel_between_phases_ends_the_run_so_the_next_phase_cannot_start()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackLease phase0 = _tracks.Acquire(run, 0, "SpAtk08_dual");
        _tracks.Complete(phase0);
        _tracks.Release(phase0);

        Assert.IsTrue(_tracks.Cancel(_local), "the cancel lands between phases and still finds the run");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy);
        Assert.Throws<InvalidOperationException>(() => _tracks.Acquire(run, 1, "SpAtk13_dual"),
            "phase 1 of a cancelled run cannot take the track");
    }

    [Test]
    public void Despawn_between_phases_ends_the_run_cancelled()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackLease phase0 = _tracks.Acquire(run, 0, "SpAtk08_dual");
        _tracks.Complete(phase0);
        _tracks.Release(phase0);

        _tracks.Unregister(_local);
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy, "Cancelled, not Broken");
        Assert.IsFalse(run.IsLive);
    }

    [Test]
    public void Claim_without_lease_then_cancel_stops_the_next_phase()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        _tracks.ClaimWithoutLease(run);
        Assert.IsTrue(_tracks.Cancel(_local), "an unplayable phase is still under the run lease");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy);
        Assert.Throws<InvalidOperationException>(() => _tracks.Acquire(run, 1, "SpAtk13_dual"));
    }

    [Test]
    public void Cancel_racing_finish_has_exactly_one_phase_result()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackLease phase0 = _tracks.Acquire(run, 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(phase0));
        Assert.IsFalse(_tracks.Cancel(phase0), "the losing cancel does not re-end the phase");
        Assert.AreEqual(PhaseAwaitResult.Completed, phase0.Task.Result);
        Assert.IsTrue(_tracks.Cancel(_local), "but the run itself is cancelled: no next phase");
        Assert.IsFalse(run.IsLive);
    }

    [Test]
    public void New_run_preempts_the_previous_run_even_between_its_phases()
    {
        RunLease a = _tracks.BeginRun(_local, 1);
        RunLease b = _tracks.BeginRun(_local, 2);
        Assert.AreEqual(PhaseAwaitResult.Preempted, a.EndedBy);
        Assert.IsTrue(b.IsLive);
        Assert.IsFalse(_tracks.IsTrackOwnedBy(a));
        Assert.IsTrue(_tracks.IsTrackOwnedBy(b));
    }

    [Test]
    public void Stale_phase_callback_does_not_complete_next_phase()
    {
        TrackLease phase1 = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(phase1), "phase 1 finishes");
        _tracks.Release(phase1);

        TrackLease phase2 = Acquire(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsFalse(_tracks.Complete(phase1), "a second finish for phase 1 arrives late");

        Assert.IsFalse(phase2.Task.IsCompleted, "the late phase-1 callback must not complete phase 2");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackLease live) && ReferenceEquals(live, phase2));
    }

    [Test]
    public void Preempted_run_cannot_release_new_run_lease()
    {
        TrackLease runA = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease runB = Acquire(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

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
        TrackLease oldPawnRun = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        _tracks.Unregister(_local);
        Assert.AreEqual(PhaseAwaitResult.Cancelled, oldPawnRun.Task.Result, "despawn cancels the old pawn's run");

        EntityHandle respawned = _tracks.Register(Local);
        TrackLease newPawnRun = Acquire(respawned, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsFalse(_tracks.Cancel(oldPawnRun), "old lease");
        Assert.IsFalse(_tracks.Release(oldPawnRun), "old lease release");
        Assert.IsFalse(_tracks.Cancel(_local), "old generation handle");
        Assert.IsFalse(newPawnRun.Task.IsCompleted, "the replacement pawn's run is untouched");
    }

    [Test]
    public void Cancel_during_preempt_callback_does_not_miss_new_run()
    {
        TrackLease runA = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease runB = Acquire(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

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
        _tracks.Unregister(_local);
        EntityHandle second = _tracks.Register(Local);

        Assert.AreNotEqual(first, second, "respawn is a new generation");
        Assert.IsFalse(_tracks.IsCurrent(first));
        Assert.IsTrue(_tracks.IsCurrent(second));
        Assert.Throws<InvalidOperationException>(
            () => Acquire(first, runId: 1, phaseId: 0, "SpAtk08_dual"),
            "a phase for the despawned generation is refused, naming the pawn");

        TrackLease live = Acquire(second, runId: 2, phaseId: 0, "SpAtk08_dual");
        Assert.IsFalse(_tracks.TryGetLive(first, out _), "the old handle does not see the new lease");
        Assert.IsTrue(_tracks.TryGetLive(second, out TrackLease seen) && ReferenceEquals(seen, live));
    }

    [Test]
    public void Remote_despawn_cancels_only_remote_run()
    {
        TrackLease local = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease remote = Acquire(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        _tracks.Unregister(_remote);

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local run keeps playing");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackLease live) && ReferenceEquals(live, local));
    }

    [Test]
    public void Remote_sit_cancels_remote_track_only()
    {
        TrackLease local = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackLease remote = Acquire(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsTrue(_tracks.Cancel(_remote), "the remote pawn sits: its own track is cancelled");

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local track is not touched");
        Assert.IsTrue(_tracks.HasLive(Local));
    }

    [Test]
    public void Lease_release_is_idempotent()
    {
        TrackLease lease = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(lease));

        Assert.IsFalse(_tracks.Release(lease), "already off the track after completion");
        Assert.IsFalse(_tracks.Release(lease), "second release is a no-op");

        TrackLease held = Acquire(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsTrue(_tracks.Release(held), "the holder releases once");
        Assert.IsFalse(_tracks.Release(held), "and the second release is a no-op");
        Assert.IsFalse(_tracks.HasLive(Local));
    }

    [Test]
    public void Run_finish_and_callback_are_exactly_once()
    {
        TrackLease lease = Acquire(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        int callbacks = 0;
        lease.Task.ContinueWith(_ => System.Threading.Interlocked.Increment(ref callbacks),
            System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously);

        Assert.IsTrue(_tracks.Complete(lease), "first finish completes");
        Assert.IsFalse(_tracks.Complete(lease), "second finish is a no-op");
        Assert.IsFalse(_tracks.Cancel(lease), "a cancel after finish is a no-op");
        _tracks.Unregister(_local);

        Assert.AreEqual(PhaseAwaitResult.Completed, lease.Task.Result, "the result stays Completed");
        lease.Task.ContinueWith(_ => { }).Wait(1000);
        System.Threading.SpinWait.SpinUntil(() => System.Threading.Volatile.Read(ref callbacks) > 0, 1000);
        Assert.AreEqual(1, System.Threading.Volatile.Read(ref callbacks), "the continuation runs once");
        Assert.AreEqual(1, lease.RunId);
        Assert.AreEqual(0, lease.PhaseId);
    }
}
