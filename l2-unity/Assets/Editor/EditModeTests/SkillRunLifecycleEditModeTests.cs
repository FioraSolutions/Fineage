using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.TestTools;

/// <summary>
/// #2148: a three-phase Mix skill (Triple Slash, skill 1 → SpAtk08/13/22 on a Dual weapon).
///
/// The phase finish resumes the skill runner synchronously inside the playable's own tick, and that
/// continuation starts the next phase on the same playable. On the old code the tick then kept
/// running with the already-overwritten state, stopped the phase it had just not started, and the
/// runner waited for a finish event that could never arrive: the cast channel stayed held until
/// Escape was pressed.
///
/// These tests use the real <see cref="AnimationManager"/>, the real <see cref="SkillAnimationRunner"/>
/// and the real <see cref="CastClipPlayable"/> on a real PlayableGraph, stepped through the
/// production path <see cref="CastClipPlayable.Evaluate(float)"/> (graph evaluation + tick), so
/// nothing depends on Play mode or on the player loop.
/// </summary>
public sealed class SkillRunLifecycleEditModeTests
{
    /// <summary>MagicSkillUseDto.InitFromNet classifies every cast from the production skillgrp table and refuses to run without it.</summary>
    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    const int ObjectId = 900001;

    /// <summary>
    /// The server's whole cast (MagicSkillUse.CastTime) of the fixture's casts: long enough that the run watchdog
    /// (#2226 5b S4, deadline max(CastTime, plan walls)) never ends a chain these tests drive; the watchdog itself is
    /// covered by SkillRunWatchdogEditModeTests.
    /// </summary>
    const int ServerCastTimeMs = 60000;
    const string Race = "MFighter";


    /// <summary>Triple Slash (skill 1): the plan the production resolver builds for this cycle, its swings resolved from the test pawn's registered body (#2168), as ExecuteCast does.</summary>
    SkillExecutionPlan PhysicalPlan(string[] cycle) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(1, 1, SkillPlanKind.Physical, cycle, _ => new SkillPlanTiming(0, 0f, System.Array.Empty<float>(), 0f, 1, false, 0, ServerCastTimeMs),
            () => _manager.BodyProfileOf(ObjectId)));

    /// <summary>
    /// #2168: the run plays the combat state its plan resolved from the body when the cast was planned. The same
    /// registered pawn re-arms afterwards (dual → bow, no re-registration, same generation): the swing and the finish
    /// the run awaits do not change — the play side never re-resolves race/weapon from the pawn (before 4c
    /// AsyncPlayAnimationTrigger resolved it at play time). The planned finish completes the run exactly once.
    /// </summary>
    [UnityTest]
    public IEnumerator Run_plays_the_combat_state_its_plan_resolved_even_if_the_pawn_rearmed()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        SkillExecutionPlan plan = PhysicalPlan(new[] { "SpAtk08" });
        Assert.AreEqual("SpAtk08_dual", plan.Phases[0].FinishEvent, "precondition: planned for the dual body");

        _actor.Weapon = "bow";

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return null;
        Assert.AreEqual("SpAtk08_dual", _manager.GetCurrentAnimationName(ObjectId), "the planned swing is played");
        Assert.IsTrue(_manager.CapturePlaybackToken(ObjectId).IsValid, "and its finish is awaited");
        Assert.IsTrue(Body.IsCastClipActive, "the planned dual clip plays on the cast graph");

        Advance(30f);
        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "the planned finish completed the run exactly once");
    }

    /// <summary>
    /// #2168 review P1: a plan is bound to the pawn generation its combat states were resolved for. A pawn that was
    /// re-registered (new model, new generation) is refused the old plan: nothing is played, the run ends Broken with
    /// the skill, objectId and both generations named.
    /// </summary>
    [UnityTest]
    public IEnumerator A_plan_built_on_one_pawn_generation_is_refused_on_the_next()
    {
        SkillExecutionPlan plan = PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" });
        EntityHandle planned = CurrentHandle();
        EntityHandle current = _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));
        Assert.AreEqual(planned.Generation + 1, current.Generation, "precondition: a new model is a new generation");

        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(
            "stale plan refused: skill=1 objectId=" + ObjectId +
            " planPawn=" + planned.ObjectId + " planGeneration=" + planned.Generation +
            " currentPawn=" + current.ObjectId + " currentGeneration=" + current.Generation));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*stale plan refused"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return Settle(run);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "refused, reported once as Broken");
        Assert.IsFalse(_manager.CapturePlaybackToken(ObjectId).IsValid, "no phase of the stale plan was played");
        Assert.IsFalse(Body.IsCastClipActive, "nothing is on the cast graph");
        Assert.AreEqual("", _manager.GetCurrentAnimationName(ObjectId), "no swing state was entered");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the run's own hold is released");
    }

    /// <summary>
    /// #2168 review remark (b): the refusal happens before the stale run takes the track. A run of the current
    /// generation (G2) is live mid-phase; a plan of the previous generation (G1) is run on the same pawn → the G1 run
    /// ends Broken, and the G2 run is neither Preempted nor stopped: it still plays its phase, keeps the cast channel
    /// (the stale run neither captures nor releases it) and completes once, releasing the channel itself.
    /// </summary>
    [UnityTest]
    public IEnumerator A_stale_plan_refused_does_not_preempt_the_live_run_of_the_current_generation()
    {
        // The old cast (G1) opened its own hold before the pawn was re-registered; the new cast (G2) opens its own.
        AnimChannel.Handle g1Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        SkillExecutionPlan stale = PhysicalPlan(new[] { "SpAtk08" });
        EntityHandle planned = CurrentHandle();
        EntityHandle current = _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));
        Assert.AreEqual(planned.Generation + 1, current.Generation, "precondition: a new model is a new generation");
        SkillExecutionPlan live = PhysicalPlan(new[] { "SpAtk08" });

        ExpectMissingCastTiming("SpAtk08_dual", 1);
        AnimChannel.Handle g2Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var liveEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task liveRun = new SkillAnimationRunner().Run(live.WithCastHold(g2Hold), ObjectId, _manager, (end, _) => liveEnds.Add(end));
        yield return null;
        Assert.AreEqual("SpAtk08_dual", _manager.GetCurrentAnimationName(ObjectId), "precondition: the G2 run is mid-phase");
        Assert.IsTrue(Body.IsCastClipActive, "precondition: its clip plays on the cast graph");

        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(
            "stale plan refused: skill=1 objectId=" + ObjectId +
            " planPawn=" + planned.ObjectId + " planGeneration=" + planned.Generation +
            " currentPawn=" + current.ObjectId + " currentGeneration=" + current.Generation));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*stale plan refused"));
        var staleEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task staleRun = new SkillAnimationRunner().Run(stale.WithCastHold(g1Hold), ObjectId, _manager, (end, _) => staleEnds.Add(end));
        yield return Settle(staleRun);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, staleEnds, "the stale plan is refused, once");
        Assert.IsEmpty(liveEnds, "the live G2 run was not told Preempted (or anything else)");
        Assert.IsFalse(liveRun.IsCompleted, "the live G2 run is still running");
        Assert.AreEqual("SpAtk08_dual", _manager.GetCurrentAnimationName(ObjectId), "its phase is still the one on screen");
        Assert.IsTrue(_manager.CapturePlaybackToken(ObjectId).IsValid, "and its finish is still awaited");
        Assert.IsTrue(Body.IsCastClipActive, "its clip was not stopped");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId),
            "the refused G1 run neither took nor released the cast channel the live G2 run plays under (ChatGPT round 1, P1)");

        Advance(30f);
        yield return Settle(liveRun);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, liveEnds, "the G2 run completed exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the cast channel is released by the G2 run's own exit");
    }

    /// <summary>
    /// ChatGPT round 2 (#2208, P1): the newer cast (G2) has opened its channel (MagicSkillUse → AnimChannel.Begin) but its
    /// run has not started. A stale plan of the old cast (G1) is refused and an unplannable exit of the old cast runs:
    /// both carry the OLD cast's hold, so neither may release G2's hold. Only G2's own run claims and releases it.
    /// </summary>
    [UnityTest]
    public IEnumerator Old_cast_exits_leave_the_newer_casts_unclaimed_hold_to_its_own_run()
    {
        AnimChannel.Handle g1Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        SkillExecutionPlan stale = PhysicalPlan(new[] { "SpAtk08" });
        EntityHandle planned = CurrentHandle();
        EntityHandle current = _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));
        AnimChannel.Handle g2Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "precondition: G2 opened the channel, no run claimed it yet");

        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(
            "stale plan refused: skill=1 objectId=" + ObjectId +
            " planPawn=" + planned.ObjectId + " planGeneration=" + planned.Generation +
            " currentPawn=" + current.ObjectId + " currentGeneration=" + current.Generation));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*stale plan refused"));
        var staleEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task staleRun = new SkillAnimationRunner().Run(stale.WithCastHold(g1Hold), ObjectId, _manager, (end, _) => staleEnds.Add(end));
        yield return Settle(staleRun);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, staleEnds, "the stale plan is refused, once");
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "the refused G1 run did not release G2's hold");

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*old-cast-unplannable"));
        var unplannedEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task unplanned = new SkillAnimationRunner().RunUnplannable(
            ObjectId, "old-cast-unplannable", CastOf(g1Hold), (end, _) => unplannedEnds.Add(end));
        yield return Settle(unplanned);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, unplannedEnds, "the unplannable exit ran, once");
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "the unplannable exit of the old cast did not release G2's hold");

        ExpectMissingCastTiming("SpAtk08_dual", 1);
        var liveEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task liveRun = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08" }).WithCastHold(g2Hold), ObjectId, _manager, (end, _) => liveEnds.Add(end));
        yield return null;
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId), "G2's run plays under its hold");
        Assert.IsFalse(AnimChannel.End(g2Hold), "once G2's run claimed it, nobody else releases it — not even the unclaimed hold");

        Advance(30f);
        yield return Settle(liveRun);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, liveEnds, "the G2 run completed exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "released by G2's own run");
    }

    /// <summary>
    /// DeepSeek round 3 (#2208): a hold that belongs to another pawn, or to another channel, is handed to a run. The run
    /// rejects it before adopting it (ends Broken, loudly) and its exit must NOT release it: the foreign owner keeps its
    /// channel. Both lifecycles — planned (<c>Run</c>) and unplanned (<c>RunUnplannable</c>) — validate through the same
    /// <c>AdoptCastHold</c>, so all four mismatches are checked.
    /// </summary>
    [UnityTest]
    public IEnumerator A_foreign_hold_is_rejected_and_never_released_by_either_lifecycle()
    {
        const int OtherPawn = ObjectId + 1;
        SkillExecutionPlan plan = PhysicalPlan(new[] { "SpAtk08" });
        AnimChannel.Kind otherKind = plan.Channel == AnimChannel.Kind.Cast ? AnimChannel.Kind.CombatSwing : AnimChannel.Kind.Cast;

        // 1. Run: the hold of ANOTHER PAWN on this plan's channel.
        AnimChannel.Handle foreign = AnimChannel.Begin(plan.Channel, new EntityHandle(OtherPawn, 1));
        ExpectRejectedHoldOfRun(OtherPawn);
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        yield return Settle(new SkillAnimationRunner().Run(plan.WithCastHold(foreign), ObjectId, _manager, (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "Run: a foreign pawn's hold ends the run Broken, once");
        Assert.IsTrue(AnimChannel.IsHeldBy(plan.Channel, OtherPawn), "Run: the other pawn still holds its channel");
        Assert.IsTrue(AnimChannel.IsCurrent(foreign), "Run: the foreign hold was not released");
        AnimChannel.Clear();

        // 2. Run: this pawn's hold of ANOTHER CHANNEL.
        foreign = AnimChannel.Begin(otherKind, new EntityHandle(ObjectId, 1));
        ExpectRejectedHoldOfRun(ObjectId);
        ends.Clear();
        yield return Settle(new SkillAnimationRunner().Run(plan.WithCastHold(foreign), ObjectId, _manager, (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "Run: a hold of another channel ends the run Broken, once");
        Assert.IsTrue(AnimChannel.IsHeldBy(otherKind, ObjectId), "Run: the other channel is still held");
        Assert.IsTrue(AnimChannel.IsCurrent(foreign), "Run: the other channel's hold was not released");
        AnimChannel.Clear();

        // 3. RunUnplannable: the hold of ANOTHER PAWN.
        foreign = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(OtherPawn, 1));
        ExpectRejectedHoldOfUnplannable();
        ends.Clear();
        yield return Settle(new SkillAnimationRunner().RunUnplannable(ObjectId, "no-plan", CastOf(foreign), (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "RunUnplannable: a foreign pawn's hold ends Broken, once");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, OtherPawn), "RunUnplannable: the other pawn still holds its channel");
        Assert.IsTrue(AnimChannel.IsCurrent(foreign), "RunUnplannable: the foreign hold was not released");
        AnimChannel.Clear();

        // 4. RunUnplannable: this pawn's hold of ANOTHER CHANNEL (a cast's own hold is the Cast channel's).
        foreign = AnimChannel.Begin(AnimChannel.Kind.CombatSwing, new EntityHandle(ObjectId, 1));
        ExpectRejectedHoldOfUnplannable();
        ends.Clear();
        yield return Settle(new SkillAnimationRunner().RunUnplannable(ObjectId, "no-plan", CastOf(foreign), (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "RunUnplannable: a hold of another channel ends Broken, once");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.CombatSwing, ObjectId), "RunUnplannable: the other channel is still held");
        Assert.IsTrue(AnimChannel.IsCurrent(foreign), "RunUnplannable: the other channel's hold was not released");
        AnimChannel.Clear();
    }

    static void ExpectRejectedHoldOfRun(int holdOwner)
    {
        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] cast hold of objectId=" + holdOwner + " kind=.*handed to the run of objectId=" + ObjectId));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*cast hold of objectId=" + holdOwner));
    }

    static void ExpectRejectedHoldOfUnplannable()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*no-plan.*REJECTED.*cast hold of objectId="));
    }

    /// <summary>The MagicSkillUse of a cast that opened <paramref name="hold"/> (what PresentLocal binds), as production hands it to RunUnplannable.</summary>
    static MagicSkillUseDto CastOf(AnimChannel.Handle hold)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(ObjectId, 0, 1177, 1, 900, 900, 0, 0, 0, 0, 0, 0, 0);
        dto.BindCastHold(hold);
        return dto;
    }

    /// <summary>
    /// DeepSeek round 4 (#2208): a run adopts only the hold of its own cast. The old cast's plan is bound to the old cast's
    /// hold (G1); a newer cast (G2) then opened the channel and has not started. The stale G1 run and the unplannable exit of
    /// the old cast end Broken and leave G2's hold current; a stale plan that was never bound to a cast hold owns nothing and
    /// releases nothing either.
    /// </summary>
    [UnityTest]
    public IEnumerator An_old_cast_never_adopts_the_newer_casts_unclaimed_hold()
    {
        AnimChannel.Handle g1Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        SkillExecutionPlan stale = PhysicalPlan(new[] { "SpAtk08" }).WithCastHold(g1Hold);
        SkillExecutionPlan unboundStale = PhysicalPlan(new[] { "SpAtk08" });
        EntityHandle planned = CurrentHandle();
        _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));
        AnimChannel.Handle g2Hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "precondition: G2 opened the channel, no run claimed it yet");
        Assert.IsFalse(AnimChannel.IsCurrent(g1Hold), "precondition: two casts, two holds (G1's hold is no longer current)");

        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("stale plan refused: skill=1 objectId=" + ObjectId));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*stale plan refused"));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        yield return Settle(new SkillAnimationRunner().Run(stale, ObjectId, _manager, (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "the stale G1 plan is refused, once");
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "the refused G1 run did not release G2's hold");

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*old-cast-unplannable"));
        ends.Clear();
        yield return Settle(new SkillAnimationRunner().RunUnplannable(
            ObjectId, "old-cast-unplannable", CastOf(g1Hold), (end, _) => ends.Add(end)));
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "the unplannable exit of the old cast ran, once");
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "the unplannable exit of the old cast did not release G2's hold");

        // A plan that was never bound to its cast's hold owns nothing and releases nothing.
        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("stale plan refused: skill=1 objectId=" + ObjectId));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*stale plan refused"));
        ends.Clear();
        yield return Settle(new SkillAnimationRunner().Run(unboundStale, ObjectId, _manager, (end, _) => ends.Add(end)));
        Assert.IsTrue(AnimChannel.IsCurrent(g2Hold), "an unbound plan released nothing");
    }

    static SkillExecutionPlan MagicPlan(string[] cycle) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(1177, 1, SkillPlanKind.Magic, cycle, _ => new SkillPlanTiming(0, 0f, System.Array.Empty<float>(), 0f, 1, false, 0, ServerCastTimeMs)));

    GameObject _pawn;

    /// <summary>The hold the cast under test opened (what MagicSkillPresentation.PresentLocal binds to its MagicSkillUse).</summary>
    AnimChannel.Handle _hold;
    Animator _animator;
    string _controllerPath;
    AnimationManager _manager;
    SilentActor _actor;
    IAnimationManager _previousRelease;
    GameObject _playerGo;
    PlayerEntity _player;
    PlayerEntity _previousPlayer;

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();
    }

    [SetUp]
    public void BuildPawn()
    {
        _hold = default;
        _pawn = new GameObject("SkillRunPawn");
        _pawn.SetActive(false);

        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(_pawn.transform, false);

        _animator = _pawn.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(_pawn, "");
        Assert.IsNotNull(avatar, "generic avatar was not built");
        Assert.IsTrue(avatar.isValid, "generic avatar is invalid");
        _animator.avatar = avatar;

        // The body token the clip resolver keys on comes from the controller asset name.
        _controllerPath = "Assets/Editor/EditModeTests/__tmp_skillrun_" + Race + "_" +
                          Guid.NewGuid().ToString("N") + ".controller";
        UnityEditor.Animations.AnimatorController controller =
            UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
        controller.AddParameter(AnimatorUtils.OBJECT_ID, AnimatorControllerParameterType.Int);
        controller.AddMotion(new AnimationClip { name = "idle", frameRate = 30f, legacy = false });
        _animator.runtimeAnimatorController = controller;
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        BaseAnimationController body = _pawn.AddComponent<BaseAnimationController>();
        _pawn.SetActive(true);
        body.SetInt(AnimatorUtils.OBJECT_ID, ObjectId);

        _manager = new AnimationManager();
        _actor = new SilentActor("dual");
        _manager.RegisterController(ObjectId, body, _actor);

        // The playable reads its finish callback from the service locator, exactly like production.
        _previousRelease = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _manager);

        // CancelCastChannel (the authoritative cancel the zone/Escape uses) ends the awaited phase of
        // the local player, so the fixture needs one. It is bound and unbound, never leaked.
        _previousPlayer = DomainPacketServices.LocalPlayer;
        _playerGo = new GameObject("SkillRunLocalPlayer");
        _player = _playerGo.AddComponent<PlayerEntity>();
        _player.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(_player);
    }

    /// <summary>
    /// A bare playable in a test world has no SetupDuration, and production logs that as a definite
    /// error. These tests assert the run lifecycle, not the cast-timing data path, so each phase
    /// playback expects exactly that one error — it is never silently swallowed.
    /// </summary>
    void ExpectMissingCastTiming(string phase, int count)
    {
        for (int i = 0; i < count; i++)
        {
            LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex(
                    "\\[CastSync\\] SpAtk playback missing cast timing objectId=" + ObjectId +
                    " phase=" + phase));
        }
    }

    [TearDown]
    public void TearDown()
    {
        if (_manager != null)
            _manager.UnregisterController(CurrentHandle());
        _manager = null;

        // Restore the locators so a later fixture does not see this fixture's manager or player.
        AnimationPacketServices.Bind(animations: _previousRelease);
        _previousRelease = null;
        DomainPacketServices.Bind(_previousPlayer);
        _previousPlayer = null;

        if (_playerGo != null)
            UnityEngine.Object.DestroyImmediate(_playerGo);
        _playerGo = null;
        _player = null;

        LogAssert.ignoreFailingMessages = false;
        AnimChannel.Clear();
        CastLease.Clear();

        if (_pawn != null)
            UnityEngine.Object.DestroyImmediate(_pawn);
        _pawn = null;
        _animator = null;

        if (!string.IsNullOrEmpty(_controllerPath))
        {
            UnityEditor.AssetDatabase.DeleteAsset(_controllerPath);
            _controllerPath = null;
        }
    }

    BaseAnimationController Body => (BaseAnimationController)_manager.GetRegisteredController(ObjectId);

    /// <summary>
    /// Advances the cast graph and runs its frame step. <see cref="CastClipPlayable.Evaluate"/> is the
    /// production path (graph evaluation + tick); no test hook is involved.
    /// </summary>
    EntityHandle CurrentHandle()
    {
        _manager.TryGetEntityHandle(ObjectId, out EntityHandle handle);
        return handle;
    }

    void Advance(float graphSeconds)
    {
        Body.EvaluateMotionGraph(graphSeconds);
    }

    /// <summary>
    /// Phase awaits resume their run asynchronously (RunContinuationsAsynchronously): the
    /// continuation is queued on the editor's synchronization context and runs on its next update.
    /// An EditMode [UnityTest] yields a frame to let it run; a blocking wait would never let it run.
    /// </summary>
    static IEnumerator Settle(Task task, string what = "run")
    {
        float deadline = Time.realtimeSinceStartup + 5f;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsTrue(task.IsCompleted, what + " did not exit within 5 s of editor updates");
    }

    /// <summary>
    /// (a) Triple Slash Dual plays all three phases through the real playable tick. No phase is
    /// closed by a stale tick tail, the run reports completion exactly once, and the cast channel is
    /// free without pressing Escape.
    /// </summary>
    [UnityTest]
    public IEnumerator Triple_slash_dual_plays_all_phases_and_releases_the_cast_channel()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 60000);

        var runner = new SkillAnimationRunner();
        int completions = 0;
        Task run = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => completions++);

        for (int phase = 0; phase < 3; phase++)
        {
            Assert.IsFalse(run.IsCompleted, "phase " + phase + " must be awaited before it finishes");
            Assert.IsTrue(Body.IsCastClipActive, "phase " + phase + " must play on the cast graph");

            Advance(phase + 1f);
            // The next phase is started by the run's continuation, queued by the async await.
            yield return null;
        }

        yield return Settle(run);
        Assert.IsTrue(run.IsCompleted, "the three-phase run must not hang");
        Assert.AreEqual(1, completions, "the run must finish exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the cast channel must be released by the finished run, not by Escape");
        // #2226: the run releases only the animation hold; the cast lease (move lock) lasts until the server's cast
        // time or an authoritative cancel, so it must survive the run's own exit.
        Assert.IsTrue(CastMoveLock.IsLockedFor(ObjectId), "the run exit must not end the server cast (move lock) before its deadline");
    }

    /// <summary>
    /// (b) A second cast arriving mid-run preempts the first: the old run ends through its own exit,
    /// the channel the newer cast opened stays held while the newer run plays, and it is released at
    /// the end of that run. The preempted run must not close it.
    /// </summary>
    [UnityTest]
    public IEnumerator Second_cast_preempts_the_first_and_only_the_new_run_completes()
    {
        // The first run plays SpAtk08 then starts SpAtk13 before it is preempted; the newer run
        // plays the full chain again. LogAssert matches expectations in arrival order.
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);

        var runner = new SkillAnimationRunner();

        int firstCompletions = 0;
        Task firstRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => firstCompletions++);

        // Phase 1 plays and finishes; the first run is now waiting on phase 2.
        Advance(1f);
        yield return null;
        Assert.IsFalse(firstRun.IsCompleted, "precondition: the first run is mid-chain");

        // A new MagicSkillUse re-opens the channel (PlayerWorldApply → PresentLocal) and takes the track.
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));

        int secondCompletions = 0;
        Task secondRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => secondCompletions++);

        yield return Settle(firstRun, "preempted run");
        Assert.IsTrue(firstRun.IsCompleted,
            "the preempted run must end through its own exit, not hang on a finish that will never come");
        Assert.AreEqual(1, firstCompletions, "the preempted run still reports its exit exactly once");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the preempted run must not close the channel the newer cast just opened");

        for (int phase = 0; phase < 3; phase++)
        {
            Advance(phase + 2f);
            yield return null;
        }

        yield return Settle(secondRun, "new run");
        Assert.IsTrue(secondRun.IsCompleted, "the new run must play to completion");
        Assert.AreEqual(1, secondCompletions, "the new run completes exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the channel is released at the end of the run that owns it, and exactly once");
    }

    /// <summary>
    /// (c) An authoritative cancel mid-run (Escape, stun, death, <c>MagicSkillCanceled</c>) drops the
    /// channel once; the run's own exit then finds its hold stale and is a no-op, and the caller is
    /// still told exactly once. No outcome can leave the channel held or complete the run twice.
    /// </summary>
    [UnityTest]
    public IEnumerator Cancelled_run_exits_once_and_its_release_is_a_noop()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);

        var runner = new SkillAnimationRunner();
        int completions = 0;
        Task run = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => completions++);

        Advance(1f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is mid-chain");

        // The cast is cancelled: drop the channel and end the awaited phase so the run exits once.
        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-cancel");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "cancel drops the channel");
        Assert.IsFalse(CastMoveLock.IsLockedFor(ObjectId), "cancel releases the move lock");

        yield return Settle(run);
        Assert.IsTrue(run.IsCompleted, "the run must not hang after a cancel");
        Assert.AreEqual(1, completions, "a cancelled run still reports its exit exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the channel stays free: a stale release is a no-op, not a second end");
    }

    /// <summary>
    /// (d) A cancel addressed to another entity's objectId must not touch this pawn's channel or run:
    /// <c>MagicSkillCanceled</c> reaches a watcher for any caster in view, and cancelling the local
    /// cast because someone else's cast ended would cut a live cast. The cancel is per owner.
    /// </summary>
    [UnityTest]
    public IEnumerator Cancel_for_a_foreign_object_id_leaves_the_local_run_alone()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);

        var runner = new SkillAnimationRunner();
        int completions = 0;
        Task run = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => completions++);

        Advance(1f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is mid-chain");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "precondition: the channel is held");

        // A remote caster's MagicSkillCanceled: a different objectId entirely.
        const int ForeignObjectId = 900777;
        MagicSkillPresentation.CancelCastChannel(ForeignObjectId, "foreign-cancel");

        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "a foreign cancel must not drop the local cast channel");
        Assert.IsFalse(run.IsCompleted, "a foreign cancel must not end the local run");

        for (int phase = 0; phase < 3; phase++)
        {
            Advance(phase + 2f);
            yield return null;
        }

        yield return Settle(run);
        Assert.IsTrue(run.IsCompleted, "the local run still plays to completion");
        Assert.AreEqual(1, completions, "and reports its exit exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the owner releases the channel at the end");
    }

    /// <summary>
    /// (e) Despawning the owner ends its run as Cancelled at once — the await gets a result instead of
    /// being dropped with the controller, and the channel hold is released once.
    /// </summary>
    [UnityTest]
    public IEnumerator Despawn_of_the_owner_ends_its_run_as_cancelled()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);

        var runner = new SkillAnimationRunner();
        int completions = 0;
        Task run = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => completions++);

        Advance(1f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is mid-chain");

        // Despawn: the entity leaves the world, so its await must resolve, not linger.
        _manager.UnregisterController(CurrentHandle());

        yield return Settle(run);
        Assert.IsTrue(run.IsCompleted, "a despawned owner must not leave its run awaiting a finish");
        Assert.AreEqual(1, completions, "the run reports its exit exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the run's own exit releases the channel hold");
    }

    /// <summary>
    /// #2226 review round 1 (blocker): despawn goes through the real teardown (<c>UnregisterController</c>) and releases the
    /// cast lease (move lock) and the animation hold with it, not only the run's own hold.
    /// </summary>
    [Test]
    public void Despawn_through_the_roster_releases_the_cast_lease_and_the_animation_hold()
    {
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 60000);
        Assert.IsTrue(MagicSkillPresentation.IsLocalCastLocked, "precondition: the local hero is rooted by its cast lease");

        _manager.UnregisterController(CurrentHandle());

        Assert.IsFalse(MagicSkillPresentation.IsLocalCastLocked, "despawn releases the cast lease (move lock)");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "despawn releases the animation hold");
    }

    /// <summary>
    /// #2226 review round 1: a new session registers the local character under the same objectId (restart to character
    /// select, same character logs in again). Registering retires the old generation through the same teardown, so the
    /// old session's lease cannot root the new character.
    /// </summary>
    [Test]
    public void Reregistering_the_same_object_id_releases_the_old_sessions_lease()
    {
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 60000);

        _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));

        Assert.IsFalse(MagicSkillPresentation.IsLocalCastLocked, "the new character starts unlocked");
        Assert.IsFalse(CastLease.IsHeld, "the old lease is gone");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "and the old animation hold with it");
    }

    /// <summary>
    /// #2226 review round 1: IsLocalCastLocked is owner-scoped. A stale lease of another owner (a previous session's
    /// character with another objectId) never roots the character that is local now.
    /// </summary>
    [Test]
    public void A_lease_of_another_owner_does_not_lock_the_local_player()
    {
        CastLease.Begin(ObjectId + 1, 60000);
        Assert.IsFalse(MagicSkillPresentation.IsLocalCastLocked, "a lease of another owner never roots the local player");

        CastLease.Begin(ObjectId, 60000);
        Assert.IsTrue(MagicSkillPresentation.IsLocalCastLocked, "its own lease does");
    }

    /// <summary>
    /// #2226 review round 1: a MagicSkillUse without a caster id throws (naming it) before any animation hold is opened,
    /// so no dangling hold or lease is left behind.
    /// </summary>
    [Test]
    public void OpenCast_without_a_caster_id_throws_and_opens_no_hold()
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(0, 0, 1177, 1, 1456, 1456, 0, 0, 0, 0, 0, 0, 0);

        var ex = Assert.Throws<System.ArgumentException>(() => MagicSkillPresentation.OpenCast(dto));
        StringAssert.Contains("[EntityHandle] no caster objectId for MagicSkillUse", ex.Message);
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "no animation hold was opened");
        Assert.IsFalse(CastLease.IsHeld, "no lease either");
        Assert.DoesNotThrow(() => dto.RequireCastHoldUnbound(), "and the dto's hold stays unbound");
    }

    /// <summary>
    /// (f) A preempted run reports <see cref="SkillRunEnd.Preempted"/> and its end reaction
    /// (the speed restore in the run's own exit) must
    /// not reset the animator speed the newer cast already set. The old run's exit runs inline while
    /// the newer run starts its first phase, so a reset here would cut the newer cast.
    /// </summary>
    [UnityTest]
    public IEnumerator Preempted_run_does_not_reset_the_new_casts_animator_speed()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        const float NewCastSpeed = 1.75f;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var runner = new SkillAnimationRunner();

        var firstEnds = new System.Collections.Generic.List<SkillRunEnd>();
        float speedAfterFirstExit = -1f;
        Task firstRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                firstEnds.Add(end);
                speedAfterFirstExit = _animator.speed;
            });

        Advance(1f);
        yield return null;
        Assert.IsFalse(firstRun.IsCompleted, "precondition: the first run is mid-chain");

        // The newer cast sets its own speed, then takes the track.
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Body.SetAnimatorSpeed(NewCastSpeed);
        var secondEnds = new System.Collections.Generic.List<SkillRunEnd>();
        Task secondRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                secondEnds.Add(end);
            });

        yield return Settle(firstRun, "preempted run");
        Assert.IsTrue(firstRun.IsCompleted, "the preempted run ends through its own exit");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Preempted }, firstEnds, "the old run is told Preempted, once");
        Assert.AreEqual(NewCastSpeed, speedAfterFirstExit, 1e-4f,
            "a preempted run must not reset the newer cast's animator speed");

        for (int phase = 0; phase < 3; phase++)
        {
            Advance(phase + 2f);
            yield return null;
        }

        yield return Settle(secondRun, "newer run");
        Assert.IsTrue(secondRun.IsCompleted, "the newer run plays to completion");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, secondEnds, "the newer run is told Completed, once");
        Assert.AreEqual(1f, _animator.speed, 1e-4f, "the run's own end restores the speed");
    }

    /// <summary>
    /// (g) An exception inside a phase (here: a pawn with no registered controller) must not leak the
    /// run: the single finally releases this run's hold once and reports Broken once, with the
    /// exception logged — not swallowed, not left as a faulted fire-and-forget task.
    /// </summary>
    [Test]
    public void Exception_in_a_phase_ends_the_run_as_broken_and_releases_its_hold()
    {
        const int Unregistered = 900555;
        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Exception"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + Unregistered + ".*threw"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(Unregistered, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Physical, new[] { "SpAtk08" },
            _ => new SkillPlanTiming(0, 0f, System.Array.Empty<float>(), 0f, 1, false, 0, ServerCastTimeMs),
            () => new SkillBodyProfile(
                new EntityHandle(Unregistered, 1), Race, "dual", _ => true, _ => null,
                new SkillAnimationMissLog(new UnityConsoleMissSink()))));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(_hold), Unregistered, _manager, (end, _) => ends.Add(end));

        Assert.IsTrue(run.IsCompleted, "the run must end, not hang");
        Assert.IsFalse(run.IsFaulted, "the exception is handled by the run's single exit");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "reported once, as Broken");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the run's own hold is released");
    }

    /// <summary>
    /// (h) StartRun without an animation manager takes the same Broken path as StartRunOverride
    /// (one lifecycle): LogError naming the miss, hold released once, caller told once.
    /// </summary>
    [Test]
    public void Run_without_an_animation_manager_is_broken_not_a_null_reference()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] run broken objectId=" + ObjectId + ".*no animation manager"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08" }).WithCastHold(_hold), ObjectId, null, (end, _) => ends.Add(end));

        Assert.IsTrue(run.IsCompleted);
        Assert.IsFalse(run.IsFaulted, "no NullReferenceException out of the run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the hold is released");
    }

    /// <summary>
    /// (i) A remote player sitting (<c>ChangeWaitType WT_SITTING</c>) ends that entity's own cast only.
    /// The slot is global, so the old <c>AnimChannel.Clear()</c> there dropped the local cast.
    /// </summary>
    [Test]
    public void Foreign_entity_sitting_does_not_drop_the_local_cast_channel()
    {
        const int ForeignObjectId = 900778;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);

        var foreignGo = new GameObject("ForeignSitter");
        try
        {
            Entity foreign = foreignGo.AddComponent<Entity>();
            foreign.Identity = new EntityIdentity { Id = ForeignObjectId };

            EntityActionVisual.PlayWaitType(foreign, WaitType.WT_SITTING);

            Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId),
                "a foreign entity sitting must not drop the local cast channel");
            Assert.IsTrue(CastMoveLock.IsLockedFor(ObjectId), "nor the local cast move lock");
        }
        finally
        {
            PostureTracker.ClearAll();
            UnityEngine.Object.DestroyImmediate(foreignGo);
        }
    }

    /// <summary>
    /// (j) An authoritative cancel of the owner ends the cast bar with the channel. The cancel used to
    /// end the awaited phase first; the run's exit then released the hold inline, and the cancel found
    /// the slot no longer held by the owner, so it skipped <c>CastBarOverlay.Cancel()</c> and the bar hung.
    /// </summary>
    /// <summary>#2226 step 5b: a Die of the caster ends its run once, as Dead (its single final transition), and frees lease and hold.</summary>
    [UnityTest]
    public IEnumerator Death_of_the_caster_mid_chain_ends_the_run_once_as_dead()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(
            "\\[CastSync\\] CAST\\.cancel channel objectId=" + ObjectId + " reason=die"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));

        Advance(1f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is mid-chain");

        Assert.IsTrue(MagicSkillPresentation.CasterDied(ObjectId), "the dead caster held the channel");
        yield return Settle(run);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Dead }, ends, "the run exits once, as Dead");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the channel is free");
        Assert.IsFalse(CastMoveLock.IsLockedFor(ObjectId), "the move lock is free");
    }

    [UnityTest]
    public IEnumerator Cancel_of_the_owner_also_cancels_the_cast_bar()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        CastLease.Begin(ObjectId, 1456);
        // CastBarOverlay.Begin needs play mode (DontDestroyOnLoad), so the bar itself cannot be driven
        // here. The cancel logs its channel line in the same block that cancels bar and move lock, so
        // that line proves the block ran for the owner.
        LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(
            "\\[CastSync\\] CAST\\.cancel channel objectId=" + ObjectId + " reason=test-cancel"));

        var runner = new SkillAnimationRunner();
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));

        Advance(1f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is mid-chain");

        Assert.IsTrue(MagicSkillPresentation.CancelCastChannel(ObjectId, "test-cancel"), "the owner held the channel");
        yield return Settle(run);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends, "the run exits once, as Cancelled");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the channel is free");
        Assert.IsFalse(CastMoveLock.IsLockedFor(ObjectId), "the move lock is free");
    }

    /// <summary>
    /// (k) Run A is cancelled while it is mid-chain. Its exit continuation is queued (asynchronous),
    /// and before it runs a newer cast B starts and sets its own animator speed. A's Cancelled end
    /// must not reset B's speed: Cancelled does not prove A still owned the track.
    /// </summary>
    [UnityTest]
    public IEnumerator Late_cancelled_exit_does_not_reset_a_newer_runs_animator_speed()
    {
        // A plays phase 1 and 2 before the cancel; B plays its phase 1 afterwards.
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        const float NewCastSpeed = 1.75f;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var runner = new SkillAnimationRunner();

        var firstEnds = new System.Collections.Generic.List<SkillRunEnd>();
        float speedAfterFirstExit = -1f;
        Task firstRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                firstEnds.Add(end);
                speedAfterFirstExit = _animator.speed;
            });

        Advance(1f);
        yield return null;
        Assert.IsFalse(firstRun.IsCompleted, "precondition: the first run is mid-chain");

        // Cancel A. Its exit continuation is queued, not run inline.
        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-cancel");

        // Before A's continuation runs, the newer cast B opens the channel, sets its speed and starts.
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Body.SetAnimatorSpeed(NewCastSpeed);
        Task secondRun = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });

        yield return Settle(firstRun, "cancelled run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, firstEnds, "A ends Cancelled, once");
        Assert.AreEqual(NewCastSpeed, speedAfterFirstExit, 1e-4f,
            "a cancelled run whose exit runs after a newer cast took the track must not reset that cast's speed");
        Assert.IsFalse(secondRun.IsCompleted, "B is still playing");
    }

    /// <summary>
    /// (l) A subscriber that throws from onComplete must not fault the run task, and the run's own
    /// release must already have happened.
    /// </summary>
    [UnityTest]
    public IEnumerator Throwing_onComplete_does_not_fault_the_run_or_skip_release()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillRun\\] onComplete subscriber threw objectId=" + ObjectId));
        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("subscriber defect"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => throw new InvalidOperationException("subscriber defect"));

        for (int phase = 0; phase < 3; phase++)
        {
            Advance(phase + 1f);
            yield return null;
        }

        yield return Settle(run);
        Assert.IsFalse(run.IsFaulted, "a throwing subscriber must not fault the run");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the run released its hold before notifying");
    }

    /// <summary>
    /// (m) Contract: a plan with no phase (the skill authors only none/empty entries) is a Completed
    /// no-op even without an animation manager. A missing cycle is not a plan at all (step 3:
    /// SkillExecutionPlanEditModeTests).
    /// </summary>
    [Test]
    public void Empty_cycle_is_a_completed_noop_even_without_an_animation_manager()
    {
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task noneCycle = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "none", "" }).WithCastHold(_hold), ObjectId, null, (end, _) => ends.Add(end));

        Assert.IsTrue(noneCycle.IsCompleted);
        Assert.IsFalse(noneCycle.IsFaulted);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends);
    }

    /// <summary>
    /// (n) Track step 2, integration (a): the pawn despawns and a new pawn with the same objectId
    /// registers while run A is mid-chain, before A's exit runs. A ends Cancelled and must not reset
    /// the new pawn's animator speed. On dev 98421b9 the exit asked "is any await registered for this
    /// objectId?" (SkillAnimationRunner.Lifecycle.cs:121); the new pawn has none yet, so A believed it
    /// owned the track and reset the new pawn's speed.
    /// </summary>
    [UnityTest]
    public IEnumerator Despawn_respawn_mid_chain_old_run_does_not_touch_the_new_pawn()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        const float NewPawnSpeed = 1.5f;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task oldRun = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                ends.Add(end);
            });

        Advance(1f);
        yield return null;
        Assert.IsFalse(oldRun.IsCompleted, "precondition: the old pawn's run is mid-chain");

        // Despawn and respawn with the same objectId before the old run's exit continuation runs.
        BaseAnimationController body = Body;
        _manager.UnregisterController(CurrentHandle());
        _manager.RegisterController(ObjectId, body, new SilentActor("dual"));
        Body.SetAnimatorSpeed(NewPawnSpeed);

        yield return Settle(oldRun, "old pawn's run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends, "the despawn cancels the old run, once");
        Assert.AreEqual(NewPawnSpeed, _animator.speed, 1e-4f,
            "the old pawn's run must not reset the respawned pawn's animator speed");
    }

    /// <summary>
    /// (o) Track step 2, integration (b): run B of the same entity starts under the same cast hold
    /// (no new Begin) while run A is mid-phase. A ends Preempted and must neither release the channel
    /// B now plays under nor reset B's speed. On dev 98421b9 both runs captured the same hold
    /// (AnimChannel.Capture: kind + objectId + generation, AnimChannel.cs:83-88) and A's exit
    /// released it (MagicSkillPresentation.EndCastChannel → AnimChannel.End, Helpers.cs:95-97).
    /// </summary>
    [UnityTest]
    public IEnumerator Preempt_mid_phase_old_run_does_not_release_the_new_runs_channel()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        const float NewCastSpeed = 1.75f;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var runner = new SkillAnimationRunner();
        var aEnds = new System.Collections.Generic.List<SkillRunEnd>();
        float speedAfterA = -1f;
        Task runA = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                aEnds.Add(end);
                speedAfterA = _animator.speed;
            });

        Advance(1f);
        yield return null;
        Assert.IsFalse(runA.IsCompleted, "precondition: A is mid-chain");

        Body.SetAnimatorSpeed(NewCastSpeed);
        Task runB = runner.Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });

        yield return Settle(runA, "preempted run A");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Preempted }, aEnds, "A is told Preempted, once");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId),
            "A's exit must not release the cast channel B plays under");
        Assert.AreEqual(NewCastSpeed, speedAfterA, 1e-4f, "A must not reset B's animator speed");
        Assert.IsFalse(runB.IsCompleted, "B is still playing");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(runB, "run B");
    }

    /// <summary>
    /// (p) Track step 2, integration (c): a remote pawn sits while the local run plays. Only the
    /// remote pawn's track is cancelled; the local run keeps its phase and its cast channel.
    /// </summary>
    [UnityTest]
    public IEnumerator Remote_sit_cancels_only_the_remote_track()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        const int RemoteObjectId = 900779;
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;

        var remoteGo = new GameObject("RemoteSitter");
        try
        {
            Entity remote = remoteGo.AddComponent<Entity>();
            remote.Identity = new EntityIdentity { Id = RemoteObjectId };
            EntityActionVisual.PlayWaitType(remote, WaitType.WT_SITTING);
        }
        finally
        {
            PostureTracker.ClearAll();
            UnityEngine.Object.DestroyImmediate(remoteGo);
        }

        yield return null;
        Assert.IsFalse(run.IsCompleted, "a remote pawn sitting must not end the local run");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId), "nor drop the local cast channel");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run, "local run");
    }

    sealed class SilentActor : ILocomotionActor
    {
        string _weapon;
        public SilentActor(string weapon) { _weapon = weapon; }

        /// <summary>The pawn re-arms in place (same registration, same generation).</summary>
        public string Weapon { set { _weapon = value; } }
        public int LocomotionObjectId => ObjectId;
        public PlayerLocomotionPlayback.Subject LocomotionSubject => default;
        public IAnimationController LocomotionController => null;
        public string LocomotionWeaponToken => _weapon;
        public bool UsesNpcLocomotionClipNames => false;
        public bool TryResolveSpeeds(
            bool walk, Animator animator, string clipName,
            out float currentMetersPerSecond, out float authoredMetersPerSecond)
        {
            currentMetersPerSecond = 0f;
            authoredMetersPerSecond = 0f;
            return false;
        }
    }

    /// <summary>
    /// #2156 review P1.1, integration: phase 0 finishes through the real clip playable
    /// (CastClipPlayable → NotifyMagicPhaseFinished) and the cancel lands before the run's
    /// continuation starts phase 1. Before the run lease the cancel found no live phase
    /// (TrackOwnerRegistry.Cancel(EntityHandle) → TryGetLive=false after End removed the lease), so
    /// phase 1 started anyway. Now the run itself is cancelled: phase 1 never starts, end = Cancelled.
    /// </summary>
    [UnityTest]
    public IEnumerator Cancel_between_phase0_and_phase1_stops_the_chain()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return null;

        Advance(1f); // phase 0 finishes; its continuation has not run yet
        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-cancel-between-phases");

        yield return Settle(run, "cancelled run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends, "the run ends Cancelled, once");
        Assert.AreNotEqual("SpAtk13_dual", _manager.GetCurrentAnimationName(ObjectId), "phase 1 never started");
    }

    /// <summary>
    /// #2156 review P1.1, integration: despawn in the same window. Before the run lease phase 1 hit
    /// RequireHandle on an unregistered pawn and threw → Broken. Now the despawn ends the run: Cancelled.
    /// </summary>
    [UnityTest]
    public IEnumerator Despawn_between_phase0_and_phase1_ends_the_run_cancelled()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return null;

        Advance(1f);
        _manager.UnregisterController(CurrentHandle());

        yield return Settle(run, "despawned run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends, "Cancelled, not Broken");
    }

    /// <summary>
    /// #2156 review P1.2, integration: a late duplicate finish of phase 0 that carries phase 1's state
    /// name (the SpAtk08→SpAtk08 case) must not complete phase 1. The finish is bound to the playback
    /// token captured when phase 0 started. Before the fix NotifyMagicPhaseFinished(objectId, name)
    /// resolved "whatever lease is live on this objectId" (AnimationManager.AwaitFinish.Helpers.cs:24-25
    /// at 6196481a74) and completed phase 1.
    /// </summary>
    [UnityTest]
    public IEnumerator Duplicate_finish_of_phase0_does_not_complete_phase1()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken phase0 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase0.IsValid, "precondition: phase 0 is awaited");

        Advance(1f);
        yield return null;
        PhaseToken phase1 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase1.IsValid && !phase1.SamePlayback(phase0), "precondition: phase 1 is awaited");
        Assert.AreEqual(phase0.LeaseId, phase1.LeaseId, "both phases play under the run's one track lease");

        _manager.NotifyMagicPhaseFinished(phase0, "SpAtk13_dual");
        yield return null;
        Assert.IsTrue(phase1.SamePlayback(_manager.CapturePlaybackToken(ObjectId)),
            "phase 0's late finish must not complete phase 1");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run);
    }

    /// <summary>
    /// #2156 review P1.2, integration: a finish from the despawned pawn's playback (older generation)
    /// must not complete the respawned pawn's phase of the same objectId.
    /// </summary>
    [UnityTest]
    public IEnumerator Finish_from_the_old_pawn_after_respawn_does_not_complete_the_new_pawns_phase()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 2); // the old pawn's run and the new pawn's run each start SpAtk08

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task oldRun = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken oldToken = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(oldToken.IsValid, "precondition: the old pawn's phase is awaited");

        BaseAnimationController body = Body;
        _manager.UnregisterController(CurrentHandle());
        _manager.RegisterController(ObjectId, body, new SilentActor("dual"));
        yield return Settle(oldRun, "old pawn's run");

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task newRun = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken newToken = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(newToken.IsValid, "precondition: the new pawn's phase is awaited");

        _manager.NotifyMagicPhaseFinished(oldToken, "SpAtk08_dual");
        yield return null;
        Assert.IsTrue(newToken.SamePlayback(_manager.CapturePlaybackToken(ObjectId)),
            "the old pawn's finish must not complete the new pawn's phase");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(newRun, "new pawn's run");
    }

    /// <summary>
    /// #2176: the run's own exit restores the speed of a pawn whose track it still owned — with a subscriber that
    /// does nothing (an NPC run, no attack state). Before, only the player attack state restored it.
    /// </summary>
    [UnityTest]
    public IEnumerator Owned_run_restores_the_pawn_speed_without_any_subscriber()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        // No second phase starts: the run is cancelled while SpAtk08 is still playing.

        Body.SetAnimatorSpeed(1.5f);
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));

        // No Advance here: a finished phase stops its cast clip, and CastClipPlayable.Stop sets animator.speed = 1
        // itself, which would hide a missing restore in the run exit (red-proof #2180 run 48978907139 was green).
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: mid-chain");
        Assert.IsTrue(Body.IsCastClipActive, "precondition: the phase clip is still playing, nothing stopped it");
        // The phase itself does not set animator.speed on this fixture; set it mid-phase.
        Body.SetAnimatorSpeed(1.5f);
        Assert.AreEqual(1.5f, _animator.speed, 1e-4f, "precondition: the pawn carries a non-default speed");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-cancel");
        yield return Settle(run, "owned run");
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends);
        Assert.AreEqual(1f, _animator.speed, 1e-4f, "the run that owned the track restored the speed itself");
    }

    SkillExecutionPlan TimedPhysicalPlan(string[] cycle) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(1, 1, SkillPlanKind.Physical, cycle,
            _ => new SkillPlanTiming(1733, 0f, new[] { 0.7f, 0.65f, 0.8f }, 0.4f, 9, true, 0, ServerCastTimeMs),
            () => _manager.BodyProfileOf(ObjectId)));

    /// <summary>
    /// #2178: the speed of every cast state the animation layer reads comes from the plan of the pawn's live run
    /// (<see cref="IAnimationManager.TryGetRunStateSpeed"/>) and from nowhere else; it is gone with the run.
    /// </summary>
    [UnityTest]
    public IEnumerator Run_hands_its_plan_phase_speeds_to_the_animation_layer_for_its_lifetime()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        SkillExecutionPlan plan = TimedPhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" });
        CastPhaseSpeeds expected = plan.PhaseSpeeds;
        Assert.AreNotEqual(expected.Mid, expected.Shot, "precondition: the plan's phases differ in speed");
        for (int i = 0; i < plan.Phases.Count; i++)
            Assert.AreEqual(expected.ForState(i), plan.Phases[i].Speed, 1e-5f, "phase " + i + " carries its state's speed");

        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, _manager.TryGetRunStateSpeed(ObjectId, 0, out _), "no run, no speed");

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: the run is playing");
        for (int state = 0; state <= 2; state++)
        {
            Assert.AreEqual(RunPhaseSpeedStatus.Found, _manager.TryGetRunStateSpeed(ObjectId, state, out float speed), "state " + state);
            Assert.AreEqual(expected.ForState(state), speed, 1e-5f, "state " + state + " speed is the plan's");
        }

        Assert.AreEqual(RunPhaseSpeedStatus.Found, _manager.TryGetLivePhase(ObjectId, out SkillPlanPhase live), "live phase");
        Assert.AreEqual(0, live.Index, "the first phase is the one playing");
        Assert.AreEqual(expected.Mid, live.Speed, 1e-5f, "and it carries the plan's Mid speed");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run, "run");
        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, _manager.TryGetRunStateSpeed(ObjectId, 0, out _), "the speeds end with the run");
    }

    /// <summary>
    /// #2178: ending a cast clip phase (CastClipPlayable.Stop) must not set the animator speed — only the plan's phases
    /// and the run's exit do. Mid-chain, after the first phase's clip stopped, the pawn keeps the speed it had.
    /// </summary>
    [UnityTest]
    public IEnumerator Ending_a_cast_clip_phase_does_not_reset_the_animator_speed()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        Body.SetAnimatorSpeed(1.5f);
        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });

        Advance(1f); // phase 0 reaches its end: the playable stops its clip, the run starts phase 1
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: mid-chain, the run still owns the pawn");
        Assert.AreEqual(1.5f, _animator.speed, 1e-4f, "a stopped clip phase left the animator speed alone");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run, "run");
        Assert.AreEqual(1f, _animator.speed, 1e-4f, "the run's exit is what restores it");
    }

    /// <summary>
    /// #2178 review 1 + step 7 PR B: a swing played with no live run is never silent and never plays at a default rate: it
    /// throws, naming the objectId, and the pawn plays no clip.
    /// </summary>
    [Test]
    public void SpAtk_playback_outside_a_run_throws_and_plays_nothing()
    {
        var ex = Assert.Throws<System.InvalidOperationException>(() =>
            Body.TryPlaySpAtkCombat(new AnimationClip { name = "SpAtk08_dual" }, "SpAtk08_dual"));

        StringAssert.Contains("[RunSpeed] CastClip.TryPlaySpAtkCombat SpAtk08_dual objectId=" + ObjectId, ex.Message);
        StringAssert.Contains("outside a skill run", ex.Message);
        Assert.IsFalse(Body.IsCastClipActive, "no clip was started at an invented speed");
    }

    /// <summary>#2178 review 2: one rule — a late state enter after the run is a warning, never an error; the state keeps its own speed.</summary>
    [Test]
    public void State_enter_after_the_run_ended_is_a_warning_and_keeps_the_authored_speed()
    {
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
            @"\[RunSpeed\] PlayerOverriddenMagicAtk CastEnd objectId=" + ObjectId + @" stateIndex=1: .*late transition"));

        bool read = RunPhaseSpeedLookup.TryReadState(
            _manager, ObjectId, 1, RunPhaseSpeedReader.StateEnter, "PlayerOverriddenMagicAtk CastEnd", out float speed);

        Assert.IsFalse(read);
        Assert.AreEqual(0f, speed, "no invented value: the reader keeps its own authored speed");
    }

    /// <summary>#2178 review 2 + step 7 PR B: reading before the runner handed the plan over is a defect for every reader and throws.</summary>
    [Test]
    public void Reading_before_the_run_got_its_plan_throws_for_every_reader()
    {
        RunLease run = _manager.BeginRun(ObjectId, 77);
        try
        {
            var state = Assert.Throws<System.InvalidOperationException>(() =>
                RunPhaseSpeedLookup.TryReadState(_manager, ObjectId, 0, RunPhaseSpeedReader.StateEnter, "state", out _));
            StringAssert.Contains("[RunSpeed] state objectId=" + ObjectId + " stateIndex=0", state.Message);
            StringAssert.Contains("before the run handed its plan", state.Message);

            var playback = Assert.Throws<System.InvalidOperationException>(() =>
                RunPhaseSpeedLookup.TryReadPhase(_manager, ObjectId, RunPhaseSpeedReader.Playback, "playback", out _));
            StringAssert.Contains("[RunSpeed] playback objectId=" + ObjectId, playback.Message);
            StringAssert.Contains("before the run handed its plan", playback.Message);
        }
        finally
        {
            _manager.EndRun(run);
        }
    }

    /// <summary>
    /// #2156 review (+): an empty cycle registers no run lease, so it is not responsible for the pawn's
    /// speed: a speed set by someone else (1.5) stays.
    /// </summary>
    [Test]
    public void Empty_cycle_is_not_responsible_for_the_pawn_speed()
    {
        Body.SetAnimatorSpeed(1.5f);
        bool? owned = null;
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "none" }).WithCastHold(_hold), ObjectId, _manager, (end, ownsTrack) =>
            {
                owned = ownsTrack;
            });

        Assert.IsTrue(run.IsCompleted, "an empty cycle completes at once");
        Assert.AreEqual(false, owned, "an empty run owns no track");
        Assert.AreEqual(1.5f, _animator.speed, 1e-4f, "and leaves the speed alone");
    }

    /// <summary>
    /// #2156 review P1.4, integration: a second RegisterController for the same objectId is a new
    /// generation with its own subscription; a run on it completes its phase exactly once and advances
    /// exactly one phase (the retired model's handler is gone, so nothing finishes twice).
    /// </summary>
    [UnityTest]
    public IEnumerator Re_register_then_finish_completes_the_phase_exactly_once()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        Assert.IsTrue(_manager.TryGetEntityHandle(ObjectId, out EntityHandle first));
        _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));
        Assert.IsTrue(_manager.TryGetEntityHandle(ObjectId, out EntityHandle second));
        Assert.AreEqual(first.Generation + 1, second.Generation, "a new model is a new generation");

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken phase0 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase0.IsValid && phase0.Entity.Equals(second));

        Advance(1f);
        yield return null;
        PhaseToken phase1 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase1.IsValid && !phase1.SamePlayback(phase0), "phase 0 completed once, phase 1 awaits");
        yield return null;
        Assert.IsTrue(phase1.SamePlayback(_manager.CapturePlaybackToken(ObjectId)), "and nothing finished it twice");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run);
    }

    /// <summary>
    /// #2156 review P1.3: the old model's late teardown (its own handle) after a newer RegisterController
    /// of the same objectId does nothing — the new pawn stays registered and its run keeps playing.
    /// Before, UnregisterController(int objectId) dropped whatever generation was current.
    /// </summary>
    [UnityTest]
    public IEnumerator Late_teardown_of_the_old_model_after_a_new_registration_is_a_noop()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        EntityHandle oldModel = CurrentHandle();
        EntityHandle newModel = _manager.RegisterController(ObjectId, Body, new SilentActor("dual"));

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return null;

        _manager.UnregisterController(oldModel);
        yield return null;

        Assert.AreEqual(newModel, CurrentHandle(), "the new pawn stays registered");
        Assert.IsFalse(run.IsCompleted, "the new pawn's run keeps playing");
        Assert.IsEmpty(ends);

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run);
    }

    /// <summary>
    /// #2156 review P1.2, state-behaviour path: the SMB of phase 0 recorded its enter
    /// (<see cref="IAnimationManager.RecordStateEnter"/>, as OnStateEnter does) and later sends a
    /// duplicate finish carrying phase 1's state name while phase 1 is live. The enter ordinal is
    /// bound to phase 0, so the duplicate completes nothing. Red mechanism: at 6196481a74 the SMB
    /// finish was NotifyMagicPhaseFinished(objectId, name) and resolved "the lease live on this
    /// objectId" (AnimationManager.AwaitFinish.Helpers.cs:24-25), completing phase 1; at 2c508e8a8d the
    /// SMB token named only the generation (same effect within one pawn).
    /// </summary>
    [UnityTest]
    public IEnumerator Duplicate_smb_finish_of_phase0_does_not_complete_phase1()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken phase0Enter = _manager.RecordStateEnter(ObjectId, "SpAtk08_dual");
        Assert.IsTrue(phase0Enter.IsValid, "precondition: phase 0's state enter is recorded");
        PhaseToken phase0 = _manager.CapturePlaybackToken(ObjectId);

        Advance(1f);
        yield return null;
        PhaseToken phase1 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase1.IsValid && !phase1.SamePlayback(phase0), "precondition: phase 1 is awaited");
        Assert.AreEqual(phase0.LeaseId, phase1.LeaseId, "both phases play under the run's one track lease");

        _manager.NotifyMagicPhaseFinished(phase0Enter, "SpAtk13_dual");
        yield return null;
        Assert.IsTrue(phase1.SamePlayback(_manager.CapturePlaybackToken(ObjectId)),
            "phase 0's state-behaviour duplicate must not complete phase 1");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run);
    }

    /// <summary>
    /// #2156 review P2.9: exactly-once through the production entry points — StartRun →
    /// CastClipPlayable → NotifyMagicPhaseFinished → the run's single exit → onComplete. Late
    /// duplicates of every phase's finish and a cancel after the end change nothing.
    /// </summary>
    [UnityTest]
    public IEnumerator Run_finish_and_callback_are_exactly_once_through_production_entry_points()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        var tokens = new System.Collections.Generic.List<PhaseToken>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));

        for (int phase = 0; phase < 3; phase++)
        {
            tokens.Add(_manager.CapturePlaybackToken(ObjectId));
            Advance(phase + 1f);
            yield return null;
        }

        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "one Completed end");

        foreach (PhaseToken token in tokens)
            _manager.NotifyMagicPhaseFinished(token, "SpAtk22_dual");
        MagicSkillPresentation.CancelCastChannel(ObjectId, "late-cancel");
        yield return null;
        yield return null;

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "late finishes and a late cancel change nothing");
        Assert.IsFalse(_manager.CapturePlaybackToken(ObjectId).IsValid, "no lease left on the track");
    }

    /// <summary>
    /// #2156 review P1.2 (SMB re-enter): the state of phase 0 is entered twice within phase 0. The
    /// second enter rebinds phase 0 (it does not wait as "unclaimed" for phase 1). Phase 1's own enter
    /// then binds phase 1: its finish completes phase 1, the stale enter's duplicate does not.
    /// </summary>
    [UnityTest]
    public IEnumerator Re_enter_within_a_phase_rebinds_it_and_the_next_phase_finishes_by_its_own_enter()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);
        ExpectMissingCastTiming("SpAtk22_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13", "SpAtk22" }).WithCastHold(_hold), ObjectId, _manager, (_, __) => { });
        yield return null;
        PhaseToken firstEnter = _manager.RecordStateEnter(ObjectId, "SpAtk08_dual");
        PhaseToken reEnter = _manager.RecordStateEnter(ObjectId, "SpAtk08_dual");
        Assert.IsTrue(firstEnter.IsValid && reEnter.IsValid);

        Advance(1f); // phase 0 finishes on the playable
        yield return null;
        PhaseToken phase1 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase1.IsValid, "precondition: phase 1 is awaited");
        PhaseToken phase1Enter = _manager.RecordStateEnter(ObjectId, "SpAtk13_dual");

        _manager.NotifyMagicPhaseFinished(reEnter, "SpAtk13_dual");
        yield return null;
        Assert.IsTrue(phase1.SamePlayback(_manager.CapturePlaybackToken(ObjectId)),
            "the re-enter of phase 0 did not leak into phase 1");

        _manager.NotifyMagicPhaseFinished(phase1Enter, "SpAtk13_dual");
        yield return null;
        Assert.IsFalse(phase1.SamePlayback(_manager.CapturePlaybackToken(ObjectId)),
            "phase 1's own enter completes it");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-end");
        yield return Settle(run);
    }

    /// <summary>
    /// #2156 review P2.6: a phase whose real clip finishes inside the very first graph step right after
    /// play (the graph is driven by hand, dt far past the clip length, in the same synchronous frame
    /// the run started) still completes its lease: the lease and the finish binding exist before the
    /// playback starts, so an immediate finish has something to land on.
    /// </summary>
    [UnityTest]
    public IEnumerator Phase_that_finishes_in_the_first_evaluate_after_play_completes_the_run()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));

        PhaseToken token = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(token.IsValid, "the phase lease (finish binding) exists as soon as play returns");
        Assert.IsTrue(Body.IsCastClipActive, "the phase plays its real clip on the cast graph");

        // Same frame, no yield: one manual step far past the clip's end.
        Advance(30f);

        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "the immediate finish completed the run once");
        Assert.IsFalse(_manager.CapturePlaybackToken(ObjectId).IsValid, "the lease was completed and released");
    }

    /// <summary>
    /// #2156 DeepSeek remark 4 through the production entry points: phase 1's state is entered ahead of
    /// phase 0's finish (exit-time transition) and then another state is entered too. Phase 1 still
    /// binds its own enter and its own SMB finish completes it; the other state's enter is reported.
    /// </summary>
    [UnityTest]
    public IEnumerator Another_states_enter_ahead_of_the_phase_does_not_cost_the_phase_its_finish()
    {
        ExpectMissingCastTiming("SpAtk08_dual", 1);
        ExpectMissingCastTiming("SpAtk13_dual", 1);

        _hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(PhysicalPlan(new[] { "SpAtk08", "SpAtk13" }).WithCastHold(_hold), ObjectId, _manager, (end, _) => ends.Add(end));
        yield return null;
        PhaseToken phase0Enter = _manager.RecordStateEnter(ObjectId, "SpAtk08_dual");
        Assert.IsTrue(phase0Enter.IsValid);

        PhaseToken phase1Enter = _manager.RecordStateEnter(ObjectId, "SpAtk13_dual");
        _manager.RecordStateEnter(ObjectId, "SpAtk22_dual");
        LogAssert.Expect(
            LogType.Warning,
            new System.Text.RegularExpressions.Regex(
                "^\\[TrackOwner\\] state enter discarded: objectId=" + ObjectId +
                " state=SpAtk22_dual enter=\\d+ reason=not the state of the acquired phase"));

        Advance(1f); // phase 0 finishes on the playable; phase 1 is acquired
        yield return null;
        PhaseToken phase1 = _manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(phase1.IsValid, "precondition: phase 1 is awaited");

        _manager.NotifyMagicPhaseFinished(phase1Enter, "SpAtk13_dual");
        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "phase 1 finished by its own enter");
    }
}
