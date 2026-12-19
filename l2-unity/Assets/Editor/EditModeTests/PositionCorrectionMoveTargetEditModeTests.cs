using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Geodata / ValidatePosition must not leave a stale click-to-move target after the server snaps
/// the pawn back (<c>PositionCorrection</c>) or sends a zero-length <c>MoveState</c>.
/// </summary>
public sealed class PositionCorrectionMoveTargetEditModeTests
{
    const int ObjectId = 90210;

    GameObject _pawnGo;
    GameObject _machineGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    PlayerEntity _player;

    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    PlayerEntity _previousLocalPlayer;

    Vector3 _blockedDestination;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;

        _machineGo = new GameObject("PosCorrectMoveTestMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.RUNNING);

        _pawnGo = new GameObject("PosCorrectMoveTestPawn");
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
        FieldInfo stateField = typeof(PlayerStatePacketServices).GetField("_playerState",
            BindingFlags.NonPublic | BindingFlags.Static);
        stateField?.SetValue(null, _machine);

        _blockedDestination = new Vector3(50f, 0f, 0f);
        _pawn.StopMove();
        _pawn.MoveToPoint(new MovementTarget(_blockedDestination, 0.1f, true));
        Assert.IsTrue(_pawn.RunningToDestination, "precondition: pawn is running toward a blocked click destination");
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            Object.DestroyImmediate(_machineGo);

        ControllerPacketServices.Bind(player: _previousPlayer);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);

        FieldInfo stateField = typeof(PlayerStatePacketServices).GetField("_playerState",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (_previousMachine == null || _previousMachine != _machine)
            stateField?.SetValue(null, _previousMachine);
    }

    [Test]
    public void PositionCorrection_backward_snap_clears_queued_move_destination()
    {
        Vector3 serverUnity = new Vector3(10f, 0f, 0f);
        _pawnGo.transform.position = new Vector3(13f, 0f, 0f);

        var apply = new PlayerWorldApply();
        apply.OnPositionCorrection(_player, serverUnity, heading: -1);

        Assert.IsFalse(_pawn.RunningToDestination,
            "authority snap must drop the stale destination so the pawn does not run into the wall again");
        Assert.AreNotEqual(PlayerState.RUNNING, _machine.State,
            "locomotion state machine should leave RUNNING after a blocked-path snap");
    }

    [Test]
    public void Zero_length_MoveState_with_client_drift_clears_queued_destination()
    {
        Vector3 serverUnity = new Vector3(10f, 0f, 0f);
        _pawnGo.transform.position = new Vector3(13f, 0f, 0f);

        var dto = CharMoveToLocationDto.FromUnity(ObjectId, serverUnity, serverUnity);
        _machine.ChangeIntention(Intention.INTENTION_MOVE_TO, dto);

        Assert.IsFalse(_pawn.RunningToDestination,
            "Stop==From must halt instead of re-issuing MoveTo toward the same cell");
        Assert.Less(VectorUtils.Distance2D(_pawnGo.transform.position, serverUnity), 0.2f,
            "client should be reconciled onto the authoritative stop cell");
    }
}