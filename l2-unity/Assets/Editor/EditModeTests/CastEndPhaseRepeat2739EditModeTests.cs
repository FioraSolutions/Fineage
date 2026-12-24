using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2739: mage cast-end (hands-up) must not replay when the motion graph chains CastMid → CastEnd → MagicShot.
/// Root cause: mid-chain <see cref="CastClipPlayable"/> stance crossfades fought the next overlay phase, and
/// <see cref="PlayerOverriddenMagicAtk"/> duplicated phase completion while the graph already owned the cast.
/// </summary>
public sealed class CastEndPhaseRepeat2739EditModeTests
{
    const int ObjectId = 9002739;
    const int WindStrike = 1177;
    const int HitMs = 4000;
    const int CastTimeMs = 60000;

    static readonly string[] WindStrikeCycle = { "CastMid", "CastEnd", "MagicShot" };

    IAnimationManager _previousAnimations;
    PlayerEntity _previousPlayer;
    GameObject _playerGo;
    SkillPlanRealTiming _fixture;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _fixture = new SkillPlanRealTiming(ObjectId, "MMagic");
        _previousAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _fixture.Manager);
        _previousPlayer = DomainPacketServices.LocalPlayer;
        _playerGo = new GameObject("Cast2739Local");
        PlayerEntity local = _playerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(local);
        AnimChannel.Clear();
        CastLease.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        AnimationPacketServices.Bind(animations: _previousAnimations);
        DomainPacketServices.Bind(_previousPlayer);
        if (_playerGo != null)
            Object.DestroyImmediate(_playerGo);
        _fixture?.Dispose();
        _fixture = null;
        AnimChannel.Clear();
        CastLease.Clear();
    }

    BaseAnimationController Body =>
        (BaseAnimationController)_fixture.Manager.GetRegisteredController(ObjectId);

    SkillExecutionPlan WindStrikePlan()
    {
        MagicSkillUseDto use = _fixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        return _fixture.Build(use, SkillPlanKind.Magic, WindStrikeCycle, null);
    }

    static void Advance(BaseAnimationController body, float seconds) => body.EvaluateMotionGraph(seconds);

    static IEnumerator Settle(Task task)
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(task.IsCompleted, "skill run did not finish");
    }

    [UnityTest]
    public IEnumerator CastGraphOwnsPhases_while_cast_override_phase_is_live()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        Assert.AreEqual(3, plan.Phases.Count);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId),
            "the first cast override phase is live on the graph");

        Advance(Body, 5f);
        yield return null;
        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId),
            "still mid-chain before the run settles");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test");
        yield return Settle(run);
        Assert.IsFalse(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId), "after cancel the graph no longer owns phases");
    }

    /// <summary>Wind Strike (tag E): all three cast override phases complete exactly once (#2739 regression).</summary>
    [UnityTest]
    public IEnumerator Magic_three_phase_cast_completes_exactly_once()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        int completions = 0;
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (_, __) => completions++);

        for (int phase = 0; phase < 3; phase++)
        {
            Assert.IsFalse(run.IsCompleted, "precondition: phase " + phase + " is still playing");
            Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));
            Assert.IsTrue(Body.IsCastClipActive, "phase " + phase + " plays on the overlay graph");
            Advance(Body, phase + 2f);
            yield return null;
        }

        yield return Settle(run);
        Assert.AreEqual(1, completions, "the cast run must complete exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "cast channel released at run exit");
    }

    /// <summary>
    /// While the graph owns phases, SMB must not complete the runner (duplicate CastEnd finish is ignored).
    /// </summary>
    [UnityTest]
    public IEnumerator Smb_cast_end_finish_is_ignored_while_motion_graph_owns_the_cast()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));
        PhaseToken live = _fixture.Manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(live.IsValid);

        // Stale SMB-style finish for a later phase name must not advance the chain.
        PhaseToken fakeEnter = _fixture.Manager.RecordStateEnter(ObjectId, "CastEnd");
        _fixture.Manager.NotifyMagicPhaseFinished(fakeEnter, "MagicShot");
        yield return null;
        Assert.IsTrue(live.SamePlayback(_fixture.Manager.CapturePlaybackToken(ObjectId)),
            "SMB duplicate must not complete the live phase");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test");
        yield return Settle(run);
    }

    [UnityTest]
    public IEnumerator Cancel_during_cast_end_phase_ends_run_once()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (end, _) => ends.Add(end));

        Advance(Body, 4f); // through CastMid into CastEnd
        yield return null;
        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));

        MagicSkillPresentation.CancelCastChannel(ObjectId, "movement-interrupt");
        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends);
        Assert.IsFalse(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));
    }

    [UnityTest]
    public IEnumerator Back_to_back_casts_preempt_first_run_without_extra_phase_finish()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold1 = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task first = new SkillAnimationRunner().Run(plan.WithCastHold(hold1), ObjectId, _fixture.Manager,
            (end, _) => ends.Add(end));
        Advance(Body, 4f);
        yield return null;

        AnimChannel.Handle hold2 = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task second = new SkillAnimationRunner().Run(plan.WithCastHold(hold2), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;
        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));

        Advance(Body, 6f);
        yield return null;
        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-second");
        yield return Settle(second);
        yield return Settle(first);

        CollectionAssert.Contains(ends, SkillRunEnd.Preempted, "the first run ends preempted");
        Assert.IsTrue(ends.Count >= 1);
    }
}