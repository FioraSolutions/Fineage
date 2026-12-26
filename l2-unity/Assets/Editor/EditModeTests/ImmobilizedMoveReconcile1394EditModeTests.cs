using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #1394: under Petrification (TURN_STONE 4515) or sitting, a ground click must not start local predicted
/// locomotion, and a zero-length server stop that arrives before the pawn moved 0.12m must drop the queued move.
/// </summary>
public sealed class ImmobilizedMoveReconcile1394EditModeTests
{
    const int ObjectId = 91394;

    GameObject _pawnGo;
    GameObject _machineGo;
    GameObject _clickGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    PlayerEntity _player;
    ClickManager _clicks;

    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    PlayerEntity _previousLocalPlayer;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;
        PostureTracker.ClearAll();

        _machineGo = new GameObject("ImmobilizedMoveTestMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.IDLE);

        _pawnGo = new GameObject("ImmobilizedMoveTestPawn");
        CharacterController cc = _pawnGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        _player = _pawnGo.AddComponent<PlayerEntity>();
        _player.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(localPlayer: _player);

        _pawn = _pawnGo.AddComponent<PlayerController>();
        typeof(PlayerController).GetField("_intention", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        _pawn.Initialize();
        _pawn.UpdateRunSpeed(10f);
        _pawn.UpdateWalkSpeed(5f);

        ControllerPacketServices.Bind(player: _pawn);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _machine);

        _clickGo = new GameObject("ImmobilizedMoveTestClicks");
        _clicks = _clickGo.AddComponent<ClickManager>();

        _pawn.StopMove();
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            Object.DestroyImmediate(_machineGo);
        if (_clickGo != null)
            Object.DestroyImmediate(_clickGo);
        PostureTracker.ClearAll();

        ControllerPacketServices.Bind(player: _previousPlayer);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _previousMachine);
    }

    void PredictClick(Vector3 destination)
    {
        MethodInfo predict = typeof(ClickManager).GetMethod("PredictLocalMoveTo", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(predict, "ClickManager.PredictLocalMoveTo");
        predict.Invoke(_clicks, new object[] { destination });
    }

    void QueueMove(Vector3 destination)
    {
        _pawn.MoveToPoint(new MovementTarget(destination, 0.1f, true));
        _machine.ChangeState(PlayerState.RUNNING);
        Assert.IsTrue(_pawn.RunningToDestination, "precondition: queued locomotion");
    }

    void ServerZeroLengthStop(Vector3 stop)
    {
        _machine.ChangeIntention(Intention.INTENTION_MOVE_TO, CharMoveToLocationDto.FromUnity(ObjectId, stop, stop));
    }

    void Petrify()
    {
        _player.ReplaceTargetEffects(new[] { new EffectHolder(4515, 1, 30, "TURN_STONE", "FLESH_STONE") });
    }

    [Test]
    public void PredictLocalMoveTo_does_not_start_while_petrified_and_resumes_after_clear()
    {
        Petrify();
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(_pawn.RunningToDestination, "petrified hero must not start predicted locomotion on click");
        Assert.AreNotEqual(PlayerState.WALKING, _machine.State);
        Assert.AreNotEqual(PlayerState.RUNNING, _machine.State);

        _player.ReplaceTargetEffects(new EffectHolder[0]);
        Assert.IsFalse(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsTrue(_pawn.RunningToDestination, "prediction resumes once the abnormal clears");
    }

    [Test]
    public void PredictLocalMoveTo_does_not_start_while_sitting()
    {
        PostureTracker.ApplyServer(ObjectId, sitting: true);

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(_pawn.RunningToDestination, "sitting hero must not start predicted locomotion on click");

        PostureTracker.ApplyServer(ObjectId, sitting: false);
        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsTrue(_pawn.RunningToDestination, "prediction resumes after standing up");
    }

    [Test]
    public void Zero_length_stop_on_pawn_halts_queued_move_when_petrified()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        _pawnGo.transform.position = here;
        QueueMove(new Vector3(30f, 0f, 5f));
        Petrify();

        ServerZeroLengthStop(here + new Vector3(0.05f, 0f, 0f));

        Assert.IsFalse(_pawn.RunningToDestination, "zero-length stop within 0.12m must drop queued locomotion while petrified");
    }

    [Test]
    public void Zero_length_stop_on_pawn_halts_queued_move_when_sitting()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        _pawnGo.transform.position = here;
        QueueMove(new Vector3(30f, 0f, 5f));
        PostureTracker.ApplyServer(ObjectId, sitting: true);

        ServerZeroLengthStop(here);

        Assert.IsFalse(_pawn.RunningToDestination, "zero-length stop within 0.12m must drop queued locomotion while sitting");
    }

    [Test]
    public void Zero_length_stop_on_pawn_halts_rejected_latest_click()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        _pawnGo.transform.position = here;

        PredictClick(new Vector3(30f, 0f, 5f));
        Assert.IsTrue(_pawn.RunningToDestination, "precondition: click predicted locomotion");

        ServerZeroLengthStop(here);

        Assert.IsFalse(_pawn.RunningToDestination, "zero-length stop answering the latest click must drop the predicted move");
    }

    [Test]
    public void Zero_length_stop_on_pawn_keeps_newer_click_after_server_leg()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        _pawnGo.transform.position = here;

        PredictClick(new Vector3(30f, 0f, 5f));
        // Server accepted the click and sent a real leg.
        Vector3 dest = new Vector3(30f, 0f, 5f);
        new PlayerWorldApply().OnMoveTo(_player, dest, here, CharMoveToLocationDto.FromUnity(ObjectId, dest, here));
        Assert.IsTrue(_pawn.RunningToDestination);

        // A repeated / older zero-length stop at the same cell must not cancel the running leg.
        ServerZeroLengthStop(here);

        Assert.IsTrue(_pawn.RunningToDestination, "stale zero-length stop must not cancel a move the server already answered");
    }

    void ServerMoveStateThroughWorldApply(Vector3 destination, Vector3 current)
    {
        new PlayerWorldApply().OnMoveTo(
            _player, destination, current, CharMoveToLocationDto.FromUnity(ObjectId, destination, current));
    }

    [Test]
    public void Zero_length_MoveState_through_OnMoveTo_keeps_sitting_hero_seated_and_clears_queued_move()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        _pawnGo.transform.position = here;
        QueueMove(new Vector3(30f, 0f, 5f));

        PostureTracker.ApplyServer(ObjectId, sitting: true);
        Assert.IsTrue(EntityActionVisual.IsSitPoseHeld(_player), "precondition: seated");

        // The zone refuses the click while sitting and answers with a zero-length MoveState at the hero's cell.
        ServerMoveStateThroughWorldApply(here, here);

        Assert.AreEqual(PostureLogical.Sitting, PostureTracker.LogicalOf(ObjectId),
            "a refused click while sitting must not change the server-confirmed posture");
        Assert.IsTrue(EntityActionVisual.IsSitPoseHeld(_player),
            "a refused click while sitting must not clear the sit pose");
        Assert.IsFalse(_pawn.RunningToDestination,
            "the zero-length stop must still drop the queued locomotion");
    }

    [Test]
    public void Real_MoveState_through_OnMoveTo_clears_sit_pose()
    {
        Vector3 here = new Vector3(5f, 0f, 5f);
        Vector3 dest = new Vector3(30f, 0f, 5f);
        _pawnGo.transform.position = here;
        PostureTracker.ApplyServer(ObjectId, sitting: true);
        Assert.IsTrue(EntityActionVisual.IsSitPoseHeld(_player), "precondition: seated");

        ServerMoveStateThroughWorldApply(dest, here);

        Assert.IsFalse(EntityActionVisual.IsSitPoseHeld(_player), "a real server move leg must clear the sit pose");
        Assert.AreEqual(PostureLogical.Standing, PostureTracker.LogicalOf(ObjectId),
            "a real server move leg interrupts the seated posture");
    }

    [Test]
    public void Enter_world_AbnormalStatusUpdate_with_turn_stone_blocks_local_click_prediction()
    {
        var status = new StatusApplyService(null);
        var dto = new AbnormalStatusUpdateDto { ObjectId = ObjectId, FullEffectSnapshot = true };
        dto.ListEffect.Add(new EffectHolder(4515, 1, 30, "TURN_STONE", "FLESH_STONE"));

        // EnterWorld self AbnormalStatusUpdate → StatusApplyService.ApplySelf (the queued apply body).
        MethodInfo applySelf = typeof(StatusApplyService).GetMethod("ApplySelf", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(applySelf, "StatusApplyService.ApplySelf");
        applySelf.Invoke(status, new object[] { dto });

        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked(),
            "TURN_STONE restored on enter world must block local movement");
        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(_pawn.RunningToDestination,
            "hero petrified by the enter-world AbnormalStatusUpdate must not start predicted locomotion on click");
    }

    [Test]
    public void Zero_length_stop_with_drift_still_halts_and_snaps()
    {
        Vector3 stop = new Vector3(10f, 0f, 0f);
        _pawnGo.transform.position = new Vector3(13f, 0f, 0f);
        QueueMove(new Vector3(50f, 0f, 0f));

        ServerZeroLengthStop(stop);

        Assert.IsFalse(_pawn.RunningToDestination);
        Assert.Less(VectorUtils.Distance2D(_pawnGo.transform.position, stop), 0.2f);
    }
}
