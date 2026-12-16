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
        AnimChannel.Handle cast = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        Assert.IsFalse(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner));
        Assert.IsTrue(AnimChannel.End(cast), "the owner releases its own hold");
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner));
    }

    [Test]
    public void Clear_releases_any_held_channel()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Clear();
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast));
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner));
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner));
    }

    /// <summary>
    /// The slot is global but ownership is per hold: a stale handle can never release the hold that
    /// replaced it, so a preempted run cannot close the channel a newer cast just opened.
    /// </summary>
    [Test]
    public void Stale_handle_is_a_noop_and_cannot_release_the_newer_hold()
    {
        AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Handle second = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));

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
        AnimChannel.Handle mine = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner));
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Other));

        // #2226 5b S5: every pawn has its own slot. Another pawn's channel opens on its own pawn and never touches the owner's.
        AnimChannel.Handle otherHold = AnimChannel.Begin(AnimChannel.Kind.Social, new EntityHandle(Other, 1));
        Assert.IsTrue(otherHold.HasOwner, "another pawn opens its own slot, not the owner's");
        AnimChannel.Handle foreignCapture = AnimChannel.Claim(otherHold, runId: 7, preemptedRunId: 0);
        Assert.AreEqual(Other, foreignCapture.ObjectId, "a capture of the other pawn's hold is that pawn's");
        Assert.IsTrue(AnimChannel.End(foreignCapture), "it releases only its own pawn's slot");
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social, Other), "the other pawn is free again");
        Assert.IsFalse(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner), "the owner's cast still blocks its own social");

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, Owner), "the owner still holds it");
        Assert.IsTrue(AnimChannel.End(mine));
    }

    /// <summary>#2226 5b S5: one pawn's cast neither blocks nor replaces another pawn's: each pawn has its own slot.</summary>
    [Test]
    public void Casts_of_two_pawns_hold_their_own_slots()
    {
        AnimChannel.Handle mine = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Handle theirs = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Other, 1));

        Assert.IsTrue(AnimChannel.IsCurrent(mine), "another pawn's cast does not replace the owner's hold");
        Assert.IsTrue(AnimChannel.IsCurrent(theirs));
        AnimChannel.ClearPawn(Other);
        Assert.IsTrue(AnimChannel.IsCurrent(mine), "an authoritative release of another pawn leaves the owner's hold");
        Assert.IsFalse(AnimChannel.IsCurrent(theirs));
        Assert.IsTrue(AnimChannel.End(mine));
    }

    [Test]
    public void Default_handle_owns_nothing()
    {
        AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        var none = default(AnimChannel.Handle);
        Assert.IsFalse(none.HasOwner);
        Assert.IsFalse(AnimChannel.End(none), "a handle that took no slot must not release one");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast));
    }

    /// <summary>ChatGPT rounds 1-2 (#2208, P1): a hold claimed by a live run is taken over only by the run that preempted it.</summary>
    [Test]
    public void A_hold_claimed_by_a_live_run_is_taken_only_by_the_run_that_preempted_it()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Handle live = AnimChannel.Claim(hold, runId: 5, preemptedRunId: 0);
        Assert.IsTrue(live.HasOwner);

        AnimChannel.Handle stranger = AnimChannel.Claim(hold, runId: 6, preemptedRunId: 0);
        Assert.IsFalse(stranger.HasOwner, "a run that preempted nobody cannot silently take a live run's hold");
        Assert.IsTrue(AnimChannel.IsCurrent(live), "the live run still owns it");

        AnimChannel.Handle wrongPreempt = AnimChannel.Claim(hold, runId: 6, preemptedRunId: 4);
        Assert.IsFalse(wrongPreempt.HasOwner, "preempting another run does not entitle to this hold");

        AnimChannel.Handle preemptor = AnimChannel.Claim(hold, runId: 7, preemptedRunId: 5);
        Assert.IsTrue(preemptor.HasOwner, "the run that preempted the claimant takes the hold over");
        Assert.IsFalse(AnimChannel.End(live), "and the preempted run's handle is stale");
        Assert.IsTrue(AnimChannel.End(preemptor));
    }

    /// <summary>
    /// ChatGPT round 2 (#2208, P1): ownership is the exact hold a cast opened, never rebuilt from the object id. A hold
    /// a newer cast of the same pawn replaced can be neither claimed nor released; the newer hold is untouched.
    /// </summary>
    [Test]
    public void A_replaced_hold_can_be_neither_claimed_nor_released()
    {
        AnimChannel.Handle older = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Handle newer = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));

        Assert.IsFalse(AnimChannel.Claim(older, runId: 5, preemptedRunId: 0).HasOwner, "the replaced hold cannot be claimed");
        Assert.IsFalse(AnimChannel.End(older), "nor released");
        Assert.IsTrue(AnimChannel.IsCurrent(newer), "the newer cast still owns the channel");
        Assert.IsFalse(AnimChannel.Claim(default(AnimChannel.Handle), runId: 6, preemptedRunId: 0).HasOwner,
            "a cast that opened no hold (remote body) claims nothing");

        AnimChannel.Handle claimed = AnimChannel.Claim(newer, runId: 7, preemptedRunId: 0);
        Assert.IsTrue(claimed.HasOwner);
        Assert.IsFalse(AnimChannel.End(newer), "once a run claimed it, the unclaimed hold no longer releases it");
        Assert.IsTrue(AnimChannel.End(claimed), "only the claimant releases it");
    }

    /// <summary>
    /// #2225 (DeepSeek round 4b): Claim itself refuses a handle that a run already claimed. The preempted run's own
    /// claimed handle (RunId 5) is handed back while the pawn's slot is still held by run 5: its generation and kind
    /// match the slot, so only the handle's own RunId tells it apart from the hold the cast opened. RED without the
    /// <c>castHold.RunId != 0</c> check: the preemptor would get a new claimed handle for a claimed one.
    /// </summary>
    [Test]
    public void Claim_refuses_a_handle_a_run_already_claimed()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Owner, 1));
        AnimChannel.Handle live = AnimChannel.Claim(hold, runId: 5, preemptedRunId: 0);
        Assert.IsTrue(live.HasOwner);
        Assert.AreEqual(5, live.RunId, "precondition: the handle is claimed by run 5");

        AnimChannel.Handle again = AnimChannel.Claim(live, runId: 7, preemptedRunId: 5);
        Assert.IsFalse(again.HasOwner, "a claimed handle is not a cast's own hold and cannot be claimed again");
        Assert.IsTrue(AnimChannel.IsCurrent(live), "the refused claim left the live run's hold untouched");
        Assert.IsTrue(AnimChannel.End(live));
    }
}
