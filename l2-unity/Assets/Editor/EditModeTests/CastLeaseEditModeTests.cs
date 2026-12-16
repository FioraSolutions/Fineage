using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2226 skill-flow step 5: the gameplay cast lease (move lock, server deadline) is split from the animation hold
/// (presentation). Each test is red while <c>CastMoveLock</c> follows <see cref="AnimChannel"/> or the run exit
/// clears it, and green once the move lock is the cast lease alone.
/// </summary>
public sealed class CastLeaseEditModeTests
{
    /// <summary>MagicSkillUseDto.InitFromNet classifies every cast from the production skillgrp table and refuses to run without it.</summary>
    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    const int Owner = 900501;
    const int Other = 900502;
    const int LongCastMs = 60000;

    AnimationManager _manager;
    IAnimationManager _previousAnimations;
    EntityHandle _pawn;

    /// <summary>
    /// #2226 5b: a cast's hold belongs to the caster's pawn generation, so opening a MagicSkillUse needs the caster's
    /// registered pawn, exactly like production (the hero's model is registered before its first cast). Bound and
    /// unbound, never leaked.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _manager = new AnimationManager();
        _pawn = _manager.RegisterController(
            Owner,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MFighter"),
            new SkillAnimationUnplayablePhaseEditModeTests.FakeLocomotionActor("1HS"));
        _previousAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _manager);
    }

    [TearDown]
    public void TearDown()
    {
        if (_manager != null)
            _manager.UnregisterController(_pawn);
        _manager = null;
        AnimationPacketServices.Bind(animations: _previousAnimations);
        _previousAnimations = null;
        AnimChannel.Clear();
        CastLease.Clear();
    }

    /// <summary>#2226 5b: the hold a MagicSkillUse opens belongs to the caster's registered pawn generation, not to a bare objectId.</summary>
    [Test]
    public void OpenCast_hold_belongs_to_the_casters_pawn_generation()
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(Owner, 0, 1177, 1, 1500, LongCastMs, 0, 0, 0, 0, 0, 0, 0);

        MagicSkillPresentation.OpenCast(dto);

        Assert.AreEqual(_pawn, dto.CastHold.Entity, "the hold is the registered pawn generation's");
        Assert.IsTrue(AnimChannel.IsCurrent(dto.CastHold));
    }

    /// <summary>
    /// #2226 5b review r1 (R8): a spawn registers the pawn synchronously, before the roster entry that lets a later packet find
    /// it (Npc/Monster/User/PlayerSpawner: RegisterAnimation precedes world.Register*). So the MagicSkillUse of a spawned remote
    /// NPC or player always finds its pawn: each opens its own hold and lease without throwing, side by side.
    /// </summary>
    [Test]
    public void OpenCast_of_each_spawned_remote_pawn_opens_its_own_hold_and_lease()
    {
        EntityHandle remote = _manager.RegisterController(
            Other,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MFighter"),
            new SkillAnimationUnplayablePhaseEditModeTests.FakeLocomotionActor("1HS"));
        var npcCast = new MagicSkillUseDto();
        npcCast.InitFromNet(Other, 0, 1177, 1, 1500, LongCastMs, 0, 0, 0, 0, 0, 0, 0);
        var playerCast = new MagicSkillUseDto();
        playerCast.InitFromNet(Owner, 0, 1177, 1, 1500, LongCastMs, 0, 0, 0, 0, 0, 0, 0);

        Assert.DoesNotThrow(() => MagicSkillPresentation.OpenCast(npcCast));
        Assert.DoesNotThrow(() => MagicSkillPresentation.OpenCast(playerCast));

        Assert.AreEqual(remote, npcCast.CastHold.Entity);
        Assert.AreEqual(_pawn, playerCast.CastHold.Entity);
        Assert.IsTrue(AnimChannel.IsCurrent(npcCast.CastHold) && AnimChannel.IsCurrent(playerCast.CastHold), "neither open replaced the other");
        Assert.IsTrue(CastLease.IsHeldBy(Other) && CastLease.IsHeldBy(Owner));
    }

    /// <summary>
    /// #2226 5b review r1 (R3): the pawn's slots are cleared when its generation is retired (despawn / new model), whatever
    /// channel they hold, so a respawned pawn of the same objectId is never blocked by the old generation's slot.
    /// </summary>
    [Test]
    public void A_respawned_pawn_is_not_blocked_by_the_old_generations_channel()
    {
        AnimChannel.Begin(AnimChannel.Kind.CombatSwing, _pawn);
        Assert.IsFalse(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner), "precondition: the old generation's swing holds the channel");

        _manager.UnregisterController(_pawn);
        EntityHandle respawned = _manager.RegisterController(
            Owner,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MFighter"),
            new SkillAnimationUnplayablePhaseEditModeTests.FakeLocomotionActor("1HS"));

        Assert.AreNotEqual(_pawn, respawned, "a new generation");
        Assert.IsTrue(AnimChannel.CanPlay(AnimChannel.Kind.Social, Owner), "the respawned pawn can play");
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.CombatSwing, Owner), "the old slot is gone");
    }

    /// <summary>#2226 5b: a caster with no registered pawn is missing data: the open throws naming it and opens nothing.</summary>
    [Test]
    public void OpenCast_of_a_caster_with_no_registered_pawn_throws_and_opens_nothing()
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(Other, 0, 1177, 1, 1500, LongCastMs, 0, 0, 0, 0, 0, 0, 0);

        var ex = Assert.Throws<System.InvalidOperationException>(() => MagicSkillPresentation.OpenCast(dto));
        StringAssert.Contains("objectId=" + Other + " has no registered pawn", ex.Message);
        Assert.IsFalse(CastLease.IsHeld, "no lease was opened");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "no hold was opened");
        Assert.DoesNotThrow(() => dto.RequireCastHoldUnbound(), "the dto's hold stays unbound");
    }

    /// <summary>A run that hangs keeps its animation hold, but the server gave no cast time: the hero is not rooted.</summary>
    [Test]
    public void Hung_run_holding_the_animation_track_does_not_hold_the_move_lock()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
        CastLease.Begin(Owner, 0);

        Assert.IsTrue(AnimChannel.IsCurrent(hold), "precondition: the hung run still holds the animation track");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "the move lock follows the server cast lease, never the animation hold");
    }

    /// <summary>The run's exit (and a watchdog release) frees only the animation track; the server cast stays live.</summary>
    [Test]
    public void Releasing_the_animation_track_keeps_the_cast_lease()
    {
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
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
        AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
        CastLease.Begin(Owner, LongCastMs);
        AnimChannel.Handle second = AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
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
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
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
        AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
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

    /// <summary>
    /// #1276 / review round 2: the lease runs on the whole cast the server sends (<c>MagicSkillUse.CastTime</c> = Mobius skillTime =
    /// hit + cool, Creature.java:1809-1815), not on the hit moment. An instant-hit skill with an aftercast has hit 0 and a
    /// long cast: the hero stays rooted for the aftercast.
    /// </summary>
    [Test]
    public void OpenCast_lease_runs_on_the_whole_cast_not_the_hit_moment()
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(Owner, 0, 1177, 1, 0, LongCastMs, 0, 0, 0, 0, 0, 0, 0);

        MagicSkillPresentation.OpenCast(dto);

        Assert.IsTrue(CastMoveLock.IsLockedFor(Owner), "the aftercast keeps the move lock: the lease follows CastTime, not HitTime");
    }

    /// <summary>A MagicSkillUse whose whole cast is 0 ms holds no lease (and ends the previous one).</summary>
    [Test]
    public void OpenCast_with_no_cast_time_holds_no_lease()
    {
        CastLease.Begin(Owner, LongCastMs);
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(Owner, 0, 1177, 1, 1500, 0, 0, 0, 0, 0, 0, 0, 0);

        MagicSkillPresentation.OpenCast(dto);

        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "CastTime 0 means no server cast: nothing roots the hero");
    }

    /// <summary>
    /// Review round 2: the lease is static, so the end of a net session must drop it. Runs the real teardown
    /// (<c>NetSession.OnDestroy</c>, what restart-to-char-select, a zone disconnect and quit all reach by destroying the
    /// session host) and checks that a later session's character with the same objectId starts unlocked.
    /// </summary>
    [Test]
    public void Session_teardown_drops_a_stale_lease_so_the_next_session_starts_unlocked()
    {
        CastLease.Begin(Owner, LongCastMs);
        AnimChannel.Begin(AnimChannel.Kind.Cast, _pawn);
        Assert.IsTrue(CastMoveLock.IsLockedFor(Owner), "precondition: the old session left a live lease");

        var host = new GameObject("CastLeaseSessionHost");
        try
        {
            NetSession.PrepareHostWithZoneClipAudio(NoOpZoneSessionClipAudio.Instance);
            var session = host.AddComponent<NetSession>();
            typeof(NetSession).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(session, null);
            typeof(NetSession).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(session, null);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }

        Assert.IsFalse(CastLease.IsHeld, "the session end cleared the lease");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner), "the next session's character with the same objectId is not rooted");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "nor does it inherit the old cast animation hold");
    }

    /// <summary>A despawn of a pawn that has no animation controller still ends its lease (the release is addressed by objectId).</summary>
    [Test]
    public void Release_of_a_caster_without_an_animation_handle_ends_its_lease()
    {
        CastLease.Begin(Owner, LongCastMs);

        // World's no-handle despawn branch goes through the roster (IAnimationRoster.RetireUnanimated), the one entry into ReleaseCaster.
        IAnimationRoster roster = new AnimationManager();
        roster.RetireUnanimated(Owner);
        Assert.IsFalse(CastLease.IsHeld, "retiring an unanimated pawn ended its lease");
        Assert.IsFalse(CastMoveLock.IsLockedFor(Owner));
    }

    /// <summary>A failed second open of the same MagicSkillUse leaves the first cast's lease and hold exactly as they were.</summary>
    [Test]
    public void A_failed_open_leaves_the_open_cast_untouched()
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(Owner, 0, 1177, 1, 1500, LongCastMs, 0, 0, 0, 0, 0, 0, 0);
        MagicSkillPresentation.OpenCast(dto);

        Assert.Throws<System.InvalidOperationException>(() => MagicSkillPresentation.OpenCast(dto));

        Assert.IsTrue(AnimChannel.IsCurrent(dto.CastHold), "the failed open did not take a second hold");
        Assert.IsTrue(CastMoveLock.IsLockedFor(Owner), "nor did it drop the lease");
    }
}
