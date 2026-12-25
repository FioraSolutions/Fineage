using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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

    TrackPhase BeginPhase(EntityHandle entity, long runId, int phaseId, string expectedFinishName) =>
        _tracks.BeginPhase(Run(entity, runId), phaseId, expectedFinishName);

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
        TrackPhase live = BeginPhase(second, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsFalse(_tracks.Unregister(_local), "the old pawn's late teardown");
        Assert.IsTrue(_tracks.IsCurrent(second));
        Assert.IsFalse(live.Task.IsCompleted, "the new pawn's phase is untouched");
    }

    [Test]
    public void Begin_phase_or_run_with_a_default_handle_throws()
    {
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginRun(default, 1));
        Assert.Throws<ArgumentNullException>(() => _tracks.BeginPhase(null, 0, "SpAtk08_dual"));
    }

    [Test]
    public void Re_register_of_a_live_pawn_retires_the_old_generation()
    {
        TrackPhase old = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        _tracks.MarkSubscribed(_local);
        EntityHandle replaced = _tracks.Register(Local);

        Assert.AreNotEqual(_local, replaced, "a new model is a new generation");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, old.Task.Result, "the old model's phase ends");
        Assert.IsFalse(_tracks.IsSubscribed(replaced), "the new model subscribes afresh");
        Assert.IsFalse(_tracks.IsSubscribed(_local), "the old subscription is dropped");
    }

    // ---- #2226 step 5b: one AnimationTrackLease per run ------------------------------------------

    [Test]
    public void Every_phase_of_a_run_plays_under_the_one_track_lease_taken_at_begin_run()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase start = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(start));
        _tracks.Release(start);
        TrackPhase release = _tracks.BeginPhase(run, 1, "SpAtk13_dual");

        Assert.AreSame(run.Track, start.Lease, "the first phase does not take a lease of its own");
        Assert.AreSame(run.Track, release.Lease, "nor does the next one re-acquire");
        Assert.AreEqual(run.Track.LeaseId, start.LeaseId);
        Assert.AreEqual(start.LeaseId, release.LeaseId, "one lease id for the whole run");
        Assert.AreEqual(run.RunId, release.RunId);
    }

    [Test]
    public void A_late_callback_of_an_earlier_phase_under_the_same_lease_matches_nothing()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase start = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        PhaseToken startToken = start.Token;
        Assert.IsTrue(_tracks.Complete(start));
        _tracks.Release(start);
        TrackPhase release = _tracks.BeginPhase(run, 1, "SpAtk13_dual");

        Assert.AreEqual(startToken.LeaseId, release.Token.LeaseId, "precondition: same run lease");
        Assert.IsFalse(_tracks.TryGetLive(startToken, out _), "the cut-off is RunId + PhaseId + LeaseId, not the lease alone");
        Assert.IsTrue(_tracks.TryGetLive(release.Token, out TrackPhase live) && ReferenceEquals(live, release));
        Assert.IsFalse(startToken.SamePlayback(release.Token));
    }

    [Test]
    public void Phases_of_one_run_only_advance()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase start = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        _tracks.Complete(start);
        _tracks.Release(start);
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginPhase(run, 0, "SpAtk08_dual"),
            "a phase is never begun twice under the run's lease");
        _tracks.SkipPhase(run, 1);
        Assert.Throws<InvalidOperationException>(() => _tracks.SkipPhase(run, 1));
    }

    [Test]
    public void A_dead_caster_ends_its_run_once_as_dead_between_phases_too()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase start = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Dead));
        Assert.AreEqual(PhaseAwaitResult.Dead, start.Task.Result, "the awaited phase is told Dead");
        Assert.AreEqual(PhaseAwaitResult.Dead, run.EndedBy, "the run's one final transition is Dead");
        Assert.IsFalse(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "a later cancel does not re-end it");
        Assert.AreEqual(PhaseAwaitResult.Dead, run.EndedBy);
        Assert.Throws<ArgumentOutOfRangeException>(() => _tracks.Cancel(_remote, PhaseAwaitResult.Preempted));
    }

    [Test]
    public void Locomotion_moved_ends_run_between_phases_like_cancel()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase phase0 = _tracks.BeginPhase(run, 0, "CastMid_magic");
        _tracks.Complete(phase0);
        _tracks.Release(phase0);

        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Moved));
        Assert.AreEqual(PhaseAwaitResult.Moved, run.EndedBy);
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginPhase(run, 1, "CastEnd_magic"));
    }

    // ---- #2156 review P1.1: run-level lease ------------------------------------------------------

    [Test]
    public void Cancel_between_phases_ends_the_run_so_the_next_phase_cannot_start()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase phase0 = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        _tracks.Complete(phase0);
        _tracks.Release(phase0);

        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "the cancel lands between phases and still finds the run");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy);
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginPhase(run, 1, "SpAtk13_dual"),
            "phase 1 of a cancelled run cannot take the track");
    }

    [Test]
    public void Despawn_between_phases_ends_the_run_cancelled()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase phase0 = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        _tracks.Complete(phase0);
        _tracks.Release(phase0);

        _tracks.Unregister(_local);
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy, "Cancelled, not Broken");
        Assert.IsFalse(run.IsLive);
    }

    [Test]
    public void Skipped_phase_then_cancel_stops_the_next_phase()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        _tracks.SkipPhase(run, 0);
        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "an unplayable phase is still under the run lease");
        Assert.AreEqual(PhaseAwaitResult.Cancelled, run.EndedBy);
        Assert.Throws<InvalidOperationException>(() => _tracks.BeginPhase(run, 1, "SpAtk13_dual"));
    }

    [Test]
    public void Cancel_racing_finish_has_exactly_one_phase_result()
    {
        RunLease run = _tracks.BeginRun(_local, 1);
        TrackPhase phase0 = _tracks.BeginPhase(run, 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(phase0));
        Assert.IsFalse(_tracks.Cancel(phase0), "the losing cancel does not re-end the phase");
        Assert.AreEqual(PhaseAwaitResult.Completed, phase0.Task.Result);
        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "but the run itself is cancelled: no next phase");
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
        TrackPhase phase1 = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(phase1), "phase 1 finishes");
        _tracks.Release(phase1);

        TrackPhase phase2 = BeginPhase(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsFalse(_tracks.Complete(phase1), "a second finish for phase 1 arrives late");

        Assert.IsFalse(phase2.Task.IsCompleted, "the late phase-1 callback must not complete phase 2");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackPhase live) && ReferenceEquals(live, phase2));
    }

    [Test]
    public void Preempted_run_cannot_release_new_run_lease()
    {
        TrackPhase runA = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackPhase runB = BeginPhase(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.AreEqual(PhaseAwaitResult.Preempted, runA.Task.Result, "A is told Preempted");
        Assert.IsFalse(_tracks.Release(runA), "A's exit releases only A's own lease");
        Assert.IsFalse(_tracks.Cancel(runA), "nor can A cancel through its stale lease");

        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackPhase live) && ReferenceEquals(live, runB),
            "B still holds the track");
        Assert.IsFalse(runB.Task.IsCompleted);
    }

    [Test]
    public void Cancelled_run_cannot_mutate_replacement_pawn()
    {
        TrackPhase oldPawnRun = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        _tracks.Unregister(_local);
        Assert.AreEqual(PhaseAwaitResult.Cancelled, oldPawnRun.Task.Result, "despawn cancels the old pawn's run");

        EntityHandle respawned = _tracks.Register(Local);
        TrackPhase newPawnRun = BeginPhase(respawned, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsFalse(_tracks.Cancel(oldPawnRun), "old lease");
        Assert.IsFalse(_tracks.Release(oldPawnRun), "old lease release");
        Assert.IsFalse(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "old generation handle");
        Assert.IsFalse(newPawnRun.Task.IsCompleted, "the replacement pawn's run is untouched");
    }

    [Test]
    public void Cancel_during_preempt_callback_does_not_miss_new_run()
    {
        TrackPhase runA = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackPhase runB = BeginPhase(_local, runId: 2, phaseId: 0, "SpAtk08_dual");

        // A's preempt result is set only after B is published, so a cancel issued while A's exit
        // runs finds B as the live phase and ends it — it cannot fall into a gap with no owner.
        Assert.AreEqual(PhaseAwaitResult.Preempted, runA.Task.Result);
        Assert.IsTrue(_tracks.Cancel(_local, PhaseAwaitResult.Cancelled), "the cancel finds the new run");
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
            () => BeginPhase(first, runId: 1, phaseId: 0, "SpAtk08_dual"),
            "a phase for the despawned generation is refused, naming the pawn");

        TrackPhase live = BeginPhase(second, runId: 2, phaseId: 0, "SpAtk08_dual");
        Assert.IsFalse(_tracks.TryGetLive(first, out _), "the old handle does not see the new lease");
        Assert.IsTrue(_tracks.TryGetLive(second, out TrackPhase seen) && ReferenceEquals(seen, live));
    }

    [Test]
    public void Remote_despawn_cancels_only_remote_run()
    {
        TrackPhase local = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackPhase remote = BeginPhase(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        _tracks.Unregister(_remote);

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local run keeps playing");
        Assert.IsTrue(_tracks.TryGetLive(_local, out TrackPhase live) && ReferenceEquals(live, local));
    }

    [Test]
    public void Remote_sit_cancels_remote_track_only()
    {
        TrackPhase local = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        TrackPhase remote = BeginPhase(_remote, runId: 2, phaseId: 0, "SpAtk08_dual");

        Assert.IsTrue(_tracks.Cancel(_remote, PhaseAwaitResult.Cancelled), "the remote pawn sits: its own track is cancelled");

        Assert.AreEqual(PhaseAwaitResult.Cancelled, remote.Task.Result);
        Assert.IsFalse(local.Task.IsCompleted, "the local track is not touched");
        Assert.IsTrue(_tracks.HasLive(Local));
    }

    [Test]
    public void Lease_release_is_idempotent()
    {
        TrackPhase lease = BeginPhase(_local, runId: 1, phaseId: 0, "SpAtk08_dual");
        Assert.IsTrue(_tracks.Complete(lease));

        Assert.IsFalse(_tracks.Release(lease), "already off the track after completion");
        Assert.IsFalse(_tracks.Release(lease), "second release is a no-op");

        TrackPhase held = BeginPhase(_local, runId: 1, phaseId: 1, "SpAtk13_dual");
        Assert.IsTrue(_tracks.Release(held), "the holder releases once");
        Assert.IsFalse(_tracks.Release(held), "and the second release is a no-op");
        Assert.IsFalse(_tracks.HasLive(Local));
    }

    // Run_finish_and_callback_are_exactly_once moved to the production path:
    // SkillRunLifecycleEditModeTests.Run_finish_and_callback_are_exactly_once_through_production_entry_points (#2156 P2.9).

    // ---- #2156 DeepSeek round 2 (remarks 3, 4): an unclaimed state enter is never lost or dropped silently ----

    static void ExpectDiscard(int objectId, string state, string reasonPart)
    {
        LogAssert.Expect(
            LogType.Warning,
            new Regex("^\\[TrackOwner\\] state enter discarded: objectId=" + objectId + " state=" + Regex.Escape(state)
                      + " enter=\\d+ reason=" + Regex.Escape(reasonPart)));
    }

    /// <summary>
    /// Remark 4: two enters wait for the next phase — the phase's own state and another state. The old
    /// single slot kept only the newest, so the other state's enter replaced the right one and the
    /// phase never got its binding. Both are kept; the right one binds, the other is reported.
    /// </summary>
    [Test]
    public void Another_states_enter_does_not_hide_the_enter_of_the_acquired_phase()
    {
        RunLease run = Run(_local, 1);
        PhaseToken right = _tracks.RecordStateEnter(_local, "SpAtk13_dual");
        _tracks.RecordStateEnter(_local, "SpAtk22_dual");

        ExpectDiscard(Local, "SpAtk22_dual", "not the state of the acquired phase (expected SpAtk13_dual)");
        TrackPhase lease = _tracks.BeginPhase(run, 1, "SpAtk13_dual");

        Assert.AreEqual(right.EnterOrdinal, lease.EnterOrdinal, "the phase's own enter is bound");
        Assert.IsTrue(_tracks.TryGetLive(right, out TrackPhase live) && live == lease);
    }

    [Test]
    public void An_enter_of_another_state_alone_is_reported_at_acquire_and_the_later_right_enter_still_binds()
    {
        RunLease run = Run(_local, 1);
        _tracks.RecordStateEnter(_local, "SpAtk22_dual");
        ExpectDiscard(Local, "SpAtk22_dual", "not the state of the acquired phase (expected SpAtk13_dual)");
        TrackPhase lease = _tracks.BeginPhase(run, 1, "SpAtk13_dual");
        Assert.AreEqual(0, lease.EnterOrdinal, "no enter of the phase's state yet");

        PhaseToken right = _tracks.RecordStateEnter(_local, "SpAtk13_dual");
        Assert.AreEqual(right.EnterOrdinal, lease.EnterOrdinal, "the right enter that comes later binds directly");
    }

    /// <summary>
    /// Binding the live phase's own re-enter must not cost the next phase its waiting enter (the old
    /// code cleared the whole slot there).
    /// </summary>
    [Test]
    public void Re_enter_of_the_live_phase_keeps_the_enter_waiting_for_the_next_phase()
    {
        TrackPhase phase0 = BeginPhase(_local, 1, 0, "SpAtk08_dual");
        PhaseToken next = _tracks.RecordStateEnter(_local, "SpAtk13_dual"); // exit-time transition ahead of the finish
        PhaseToken reEnter = _tracks.RecordStateEnter(_local, "SpAtk08_dual");
        Assert.AreEqual(reEnter.EnterOrdinal, phase0.EnterOrdinal);

        TrackPhase phase1 = _tracks.BeginPhase(Run(_local, 1), 1, "SpAtk13_dual");
        Assert.AreEqual(next.EnterOrdinal, phase1.EnterOrdinal, "the waiting enter binds to the next phase");
    }

    /// <summary>Remark 3: an enter still waiting when a new run begins is stale; it is reported with entity, state and run.</summary>
    [Test]
    public void Stale_enter_at_begin_of_run_is_reported_with_entity_state_and_run()
    {
        _tracks.RecordStateEnter(_local, "SpAtk13_dual");
        LogAssert.Expect(
            LogType.Warning,
            new Regex("^\\[TrackOwner\\] state enter discarded: objectId=" + Local + " state=SpAtk13_dual enter=\\d+ "
                      + "reason=stale at begin of run run=7 "));
        _tracks.BeginRun(_local, 7);
        TrackPhase lease = BeginPhase(_local, 7, 0, "SpAtk13_dual");
        Assert.AreEqual(0, lease.EnterOrdinal, "the stale enter does not bind the new run's phase");
    }

    [Test]
    public void Repeated_enter_of_a_waiting_state_reports_the_superseded_one_and_keeps_the_newest()
    {
        RunLease run = Run(_local, 1);
        _tracks.RecordStateEnter(_local, "SpAtk13_dual");
        ExpectDiscard(Local, "SpAtk13_dual", "superseded by a newer enter of the same state");
        PhaseToken newest = _tracks.RecordStateEnter(_local, "SpAtk13_dual");

        TrackPhase lease = _tracks.BeginPhase(run, 1, "SpAtk13_dual");
        Assert.AreEqual(newest.EnterOrdinal, lease.EnterOrdinal);
    }

    [Test]
    public void Unregister_reports_the_enters_it_drops()
    {
        _tracks.RecordStateEnter(_local, "SpAtk13_dual");
        ExpectDiscard(Local, "SpAtk13_dual", "pawn unregistered");
        _tracks.Unregister(_local);
    }
}
