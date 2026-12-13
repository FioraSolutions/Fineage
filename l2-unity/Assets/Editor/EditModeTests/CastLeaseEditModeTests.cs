using NUnit.Framework;

/// <summary>
/// #2226 skill-flow step 5: the gameplay cast lease (move lock, server deadline) is split from the animation hold
/// (presentation). Each test is red while <c>CastMoveLock</c> follows <see cref="AnimChannel"/> or the run exit
/// clears it, and green once the move lock is the cast lease alone.
/// </summary>
public sealed class CastLeaseEditModeTests
{
    const int Owner = 900501;
    const int Other = 900502;
    const int LongCastMs = 60000;

    [TearDown]
    public void TearDown()
    {
        AnimChannel.Clear();
        CastLease.Clear();
    }

    /// <summary>A run that hangs keeps its animation hold, but the server gave no cast time: the hero is not rooted.</summary>
    [Test]
    public void Hung_run_holding_the_animation_track_does_not_hold_the_move_lock()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, 0);

        Assert.IsTrue(AnimChannel.IsCurrent(hold), "precondition: the hung run still holds the animation track");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "the move lock follows the server cast lease, never the animation hold");
    }

    /// <summary>The run's exit (and a watchdog release) frees only the animation track; the server cast stays live.</summary>
    [Test]
    public void Releasing_the_animation_track_keeps_the_cast_lease()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, LongCastMs);

        Assert.IsTrue(MagicSkillPresentation.ReleaseCastChannel(hold), "the run releases its own animation hold");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the animation track is free");
        Assert.IsTrue(CastLease.IsHeldBy(Owner), "the cast lease waits for the server deadline or an explicit cancel");
        Assert.IsTrue(CastMoveLock.IsLockedFor(Owner), "so the hero stays rooted for the server's cast time");
    }

    /// <summary>A preempted run's late release can neither free the newer cast's track nor its cast lease.</summary>
    [Test]
    public void Late_release_of_a_preempted_run_is_ignored()
    {
        AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, LongCastMs);
        AnimChannel.Handle second = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, LongCastMs);

        Assert.IsFalse(MagicSkillPresentation.ReleaseCastChannel(first), "the preempted run's late release owns nothing");
        Assert.IsTrue(AnimChannel.IsCurrent(second), "the newer run keeps its track");
        Assert.IsTrue(CastMoveLock.IsLockedFor(Owner), "and the newer cast keeps its lease");
    }

    /// <summary>
    /// Despawn / MagicSkillCanceled after the run already gave its track back (completed early) still ends the server
    /// cast: the lease is cancelled on its own owner check, not only when the animation hold is still held.
    /// </summary>
    [Test]
    public void Authoritative_cancel_releases_the_cast_lease_after_the_track_was_released()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, LongCastMs);
        MagicSkillPresentation.ReleaseCastChannel(hold);

        Assert.IsTrue(MagicSkillPresentation.CancelCastChannel(Owner, "test-cancel"), "the cancel ends the live lease");
        Assert.IsFalse(CastLease.IsHeld, "the cast lease is released");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "and the move lock with it");
    }

    /// <summary>The authoritative cancel (MagicSkillCanceled, Escape, sit...) releases both the animation track and the cast lease. The despawn path itself is covered in SkillRunLifecycleEditModeTests.</summary>
    [Test]
    public void CancelCastChannel_releases_both_leases()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        CastLease.Begin(Owner, LongCastMs);

        Assert.IsTrue(MagicSkillPresentation.CancelCastChannel(Owner, "test-cancel"));
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the animation track is released");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "the cast lease is released");
    }

    /// <summary>A cancel for another caster (a watcher's MagicSkillCanceled) is not ours.</summary>
    [Test]
    public void Foreign_cancel_keeps_the_cast_lease()
    {
        CastLease.Begin(Owner, LongCastMs);

        Assert.IsFalse(MagicSkillPresentation.CancelCastChannel(Other, "magic-skill-canceled"));
        Assert.IsTrue(CastLease.IsHeldBy(Owner));
    }
}
