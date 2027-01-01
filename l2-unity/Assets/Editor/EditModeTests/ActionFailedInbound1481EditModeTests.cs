using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #1481: decode and apply inbound <see cref="NetOpcode.ActionFailed"/> without gait or locomotion side effects.</summary>
public sealed class ActionFailedInbound1481EditModeTests
{
    const int ObjectId = 91481;
    const int SkillId = 8;

    GameObject _pawnGo;
    GameObject _machineGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    PlayerEntity _player;

    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    PlayerEntity _previousLocalPlayer;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;
        SkillActivationGate.Reset();

        _machineGo = new GameObject("ActionFailedMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.RUNNING);

        _pawnGo = new GameObject("ActionFailedPawn");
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

        Vector3 dest = new Vector3(40f, 0f, 0f);
        _pawn.MoveToPoint(new MovementTarget(dest, 0.1f, true));
        _machine.ChangeIntention(
            Intention.INTENTION_MOVE_TO,
            CharMoveToLocationDto.FromUnity(ObjectId, dest, _pawn.transform.position));
        LocalMovementReconcile.NoteLocalMovePrediction(_pawn.transform.position);

        Assert.IsTrue(_pawn.RunningToDestination);
        Assert.AreEqual(PlayerState.RUNNING, _machine.State);
        Assert.AreEqual(Intention.INTENTION_MOVE_TO, _machine.Intention);
    }

    [TearDown]
    public void TearDown()
    {
        SkillActivationGate.Reset();
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            Object.DestroyImmediate(_machineGo);

        ControllerPacketServices.Bind(player: _previousPlayer);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _previousMachine);
    }

    [Test]
    public void Wire_frame_decodes_ActionFailed_through_zone_decoder()
    {
        byte[] payload = NetCodec.EncodeActionFailed();
        Assert.AreEqual(0, payload.Length);

        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(new PacketEnvelope
        {
            Opcode = NetOpcode.ActionFailed,
            Payload = payload
        });

        Assert.AreEqual(NetOpcode.ActionFailed, packet.Opcode);
        Assert.IsNull(packet.Body);
        Assert.Throws<System.FormatException>(() => NetCodec.DecodeActionFailed(new byte[] { 1 }));
    }

    [Test]
    public void Apply_unlocks_move_intention_without_stopping_locomotion_or_gait()
    {
        bool runningBefore = _player.Running;
        InboundActionFailedApply.Apply();

        Assert.IsTrue(_pawn.RunningToDestination, "ActionFailed must not halt an active run");
        Assert.AreEqual(PlayerState.RUNNING, _machine.State, "ActionFailed must not force IDLE locomotion state");
        Assert.AreEqual(Intention.INTENTION_IDLE, _machine.Intention, "ActionFailed must drop the click-move intention");
        Assert.AreEqual(runningBefore, _player.Running, "ActionFailed must not change gait");
    }

    [Test]
    public void Apply_unlocks_pending_skill_press_without_cast_lease()
    {
        SkillActivationGate.OnRequested(SkillId);
        Assert.IsTrue(SkillActivationGate.Tracker.AwaitingResponse);

        _machine.ChangeState(PlayerState.MAGIC_SKILLS);
        InboundActionFailedApply.Apply();

        Assert.IsFalse(SkillActivationGate.Tracker.AwaitingResponse);
        Assert.AreEqual(Intention.INTENTION_IDLE, _machine.Intention);
        Assert.AreEqual(PlayerState.IDLE, _machine.State, "a refused skill press returns to idle, same as Reject");
    }
}