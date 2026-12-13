using NUnit.Framework;

public sealed class AnimChannelEditModeTests
{
    const int Owner = 1001;
    const int Other = 1002;

    [TearDown]
    public void TearDown()
    {
        AnimChannel.Clear();
    }

    [Test]
    public void Cast_channel_blocks_social_until_released()
    {
        AnimChannel.Handle cast = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        Assert.IsFalse(AnimChannel.CanPlay(AnimChannel.Kind.Social));
        Assert.IsTrue(AnimChannel.End(cast), "the owner releases its own hold");
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social));
    }

    [Test]
    public void Clear_releases_any_held_channel()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        AnimChannel.Clear();
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast));
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner));
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social));
    }

    /// <summary>
    /// The slot is global but ownership is per hold: a stale handle can never release the hold that
    /// replaced it, so a preempted run cannot close the channel a newer cast just opened.
    /// </summary>
    [Test]
    public void Stale_handle_is_a_noop_and_cannot_release_the_newer_hold()
    {
        AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        AnimChannel.Handle second = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);

        Assert.IsFalse(AnimChannel.End(first), "the old hold must not release the newer hold");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the newer cast keeps its channel");
        Assert.IsTrue(AnimChannel.IsCurrent(second), "the newer hold is still current");
        Assert.IsFalse(AnimChannel.IsCurrent(first), "the old hold is no longer current");

        Assert.IsTrue(AnimChannel.End(second), "the owner releases the slot");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the channel is free");
        Assert.IsFalse(AnimChannel.End(second), "and it is released exactly once");
    }

    /// <summary>
    /// The channel records whose cast it is: another entity's handle and another entity's capture own
    /// nothing, so a foreign cancel or a foreign run can never cut the holder's channel.
    /// </summary>
    [Test]
    public void Another_entity_owns_nothing_and_cannot_release_the_holder()
    {
        AnimChannel.Handle mine = AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner));
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Other));

        AnimChannel.Handle foreignCapture = AnimChannel.Capture(AnimChannel.Kind.Cast, Other, runId: 7);
        Assert.IsFalse(foreignCapture.HasOwner, "another entity does not capture the owner's hold");
        Assert.IsFalse(AnimChannel.End(foreignCapture), "and cannot release it");

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner), "the owner still holds it");
        Assert.IsTrue(AnimChannel.End(mine));
    }

    [Test]
    public void Default_handle_owns_nothing()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        var none = default(AnimChannel.Handle);
        Assert.IsFalse(none.HasOwner);
        Assert.IsFalse(AnimChannel.End(none), "a handle that took no slot must not release one");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast));
    }

    /// <summary>ChatGPT round 1 (#2208, P1): a hold claimed by a live run is taken over only by the run that preempted it.</summary>
    [Test]
    public void A_hold_claimed_by_a_live_run_is_taken_only_by_the_run_that_preempted_it()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        AnimChannel.Handle live = AnimChannel.Capture(AnimChannel.Kind.Cast, Owner, runId: 5);
        Assert.IsTrue(live.HasOwner);

        AnimChannel.Handle stranger = AnimChannel.Capture(AnimChannel.Kind.Cast, Owner, runId: 6);
        Assert.IsFalse(stranger.HasOwner, "a run that preempted nobody cannot silently take a live run's hold");
        Assert.IsTrue(AnimChannel.IsCurrent(live), "the live run still owns it");

        AnimChannel.Handle wrongPreempt = AnimChannel.Capture(AnimChannel.Kind.Cast, Owner, runId: 6, preemptedRunId: 4);
        Assert.IsFalse(wrongPreempt.HasOwner, "preempting another run does not entitle to this hold");

        AnimChannel.Handle preemptor = AnimChannel.Capture(AnimChannel.Kind.Cast, Owner, runId: 7, preemptedRunId: 5);
        Assert.IsTrue(preemptor.HasOwner, "the run that preempted the claimant takes the hold over");
        Assert.IsFalse(AnimChannel.End(live), "and the preempted run's handle is stale");
        Assert.IsTrue(AnimChannel.End(preemptor));
    }

    /// <summary>The presentation hold (what a run releases when it never claimed anything) never cuts a claimed hold.</summary>
    [Test]
    public void The_presentation_hold_releases_only_an_unclaimed_hold()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        AnimChannel.Handle presentation = AnimChannel.Presentation(AnimChannel.Kind.Cast, Owner);
        Assert.IsTrue(presentation.HasOwner);
        Assert.IsFalse(AnimChannel.Presentation(AnimChannel.Kind.Cast, Other).HasOwner, "another entity's presentation hold is nothing");

        AnimChannel.Capture(AnimChannel.Kind.Cast, Owner, runId: 5);
        Assert.IsFalse(AnimChannel.End(presentation), "a run claimed the hold: the presentation handle must not release it");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner));

        AnimChannel.Begin(AnimChannel.Kind.Cast, Owner);
        Assert.IsTrue(AnimChannel.End(AnimChannel.Presentation(AnimChannel.Kind.Cast, Owner)), "an unclaimed hold is released by its own cast");
    }
}
