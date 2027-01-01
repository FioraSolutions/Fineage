using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3276: Snipe / Ultimate Defence immobilize buffs must block local click prediction, keyboard move packets,
/// and server MoveState legs while active, then unlock when the abnormal row clears.
/// </summary>
public sealed class ImmobilizeBuffMove3276EditModeTests
{
    const int ObjectId = 93276;

    GameObject _pawnGo;
    GameObject _machineGo;
    GameObject _clickGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    PlayerEntity _player;
    ClickManager _clicks;
    RecordingZoneTransport _transport;

    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    PlayerEntity _previousLocalPlayer;
    IZoneTransport _previousTransport;
    CameraController _previousCamera;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;
        _previousTransport = ZoneCommands.Transport;
        _previousCamera = CameraPacketServices.Controller;

        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);

        _machineGo = new GameObject("ImmobilizeBuffMoveTestMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.IDLE);

        _pawnGo = new GameObject("ImmobilizeBuffMoveTestPawn");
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

        _clickGo = new GameObject("ImmobilizeBuffMoveTestClicks");
        _clicks = _clickGo.AddComponent<ClickManager>();

        _pawn.StopMove();
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawnGo != null)
            UnityEngine.Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            UnityEngine.Object.DestroyImmediate(_machineGo);
        if (_clickGo != null)
            UnityEngine.Object.DestroyImmediate(_clickGo);

        ControllerPacketServices.Bind(player: _previousPlayer);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _previousMachine);
        ZoneCommands.Bind(_previousTransport);
        CameraPacketServices.Bind(_previousCamera);
    }

    void ApplySnipe() =>
        _player.ReplaceTargetEffects(new[] { new EffectHolder(313, 1, 120, "SNIPE", "") });

    void ApplyUltimateDefence() =>
        _player.ReplaceTargetEffects(new[] { new EffectHolder(110, 1, 30, "PD_UP_SPECIAL", "ULTIMATE_DEFENCE") });

    void PredictClick(Vector3 destination)
    {
        MethodInfo predict = typeof(ClickManager).GetMethod("PredictLocalMoveTo", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(predict);
        predict.Invoke(_clicks, new object[] { destination });
    }

    void SendKeyboardMoveStep()
    {
        var cameraGo = new GameObject("keyboard-test-camera");
        var camera = cameraGo.AddComponent<CameraController>();
        cameraGo.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        CameraPacketServices.Bind(camera);

        var inputGo = new GameObject("keyboard-test-input");
        var input = inputGo.AddComponent<InputManager>();
        SetInputFlag(input, nameof(InputManager.Move), true);
        SetInputFlag(input, nameof(InputManager.MoveForward), true);
        ControllerPacketServices.Bind(input: input);

        var keyboardGo = new GameObject("keyboard-move");
        var keyboard = keyboardGo.AddComponent<KeyboardMoveController>();
        typeof(KeyboardMoveController).GetField("_nextSendTime", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(keyboard, 0f);
        keyboard.SendMessage("Update");

        UnityEngine.Object.DestroyImmediate(keyboardGo);
        UnityEngine.Object.DestroyImmediate(inputGo);
        UnityEngine.Object.DestroyImmediate(cameraGo);
    }

    static void SetInputFlag(InputManager input, string propertyName, bool value)
    {
        PropertyInfo prop = typeof(InputManager).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(prop, propertyName);
        prop.SetValue(input, value);
    }

    void ServerMoveLeg(Vector3 from, Vector3 to)
    {
        _machine.ChangeIntention(Intention.INTENTION_MOVE_TO, CharMoveToLocationDto.FromUnity(ObjectId, to, from));
    }

    [Test]
    public void Snipe_blocks_movement_gate_and_click_prediction()
    {
        ApplySnipe();
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsFalse(_pawn.RunningToDestination);

        _player.ReplaceTargetEffects(new EffectHolder[0]);
        Assert.IsFalse(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(20f, 0f, 0f));
        Assert.IsTrue(_pawn.RunningToDestination);
    }

    [Test]
    public void UltimateDefence_blocks_movement_gate_and_click_prediction()
    {
        ApplyUltimateDefence();
        Assert.IsTrue(LocalMovementReconcile.IsLocalPlayerMovementBlocked());

        PredictClick(new Vector3(15f, 0f, 0f));
        Assert.IsFalse(_pawn.RunningToDestination);

        _player.ReplaceTargetEffects(new EffectHolder[0]);
        PredictClick(new Vector3(15f, 0f, 0f));
        Assert.IsTrue(_pawn.RunningToDestination);
    }

    [Test]
    public void Snipe_keyboard_move_sends_no_MoveToCommand()
    {
        ApplySnipe();
        _transport.Commands.Clear();
        SendKeyboardMoveStep();
        Assert.AreEqual(0, _transport.Commands.Count, "keyboard locomotion must not send while Snipe is active");
    }

    [Test]
    public void Snipe_server_move_leg_does_not_start_local_locomotion()
    {
        Vector3 here = new Vector3(3f, 0f, 3f);
        _pawnGo.transform.position = here;
        ApplySnipe();

        ServerMoveLeg(here, new Vector3(25f, 0f, 3f));
        Assert.IsFalse(_pawn.RunningToDestination);
    }

    [Test]
    public void OnSelfAbnormalEffectsUpdated_halts_running_leg_when_snipe_lands()
    {
        Vector3 here = new Vector3(1f, 0f, 1f);
        _pawnGo.transform.position = here;
        _pawn.MoveToPoint(new MovementTarget(new Vector3(40f, 0f, 1f), 0.1f, true));
        _machine.ChangeState(PlayerState.RUNNING);
        Assert.IsTrue(_pawn.RunningToDestination);

        ApplySnipe();
        LocalMovementReconcile.OnSelfAbnormalEffectsUpdated();

        Assert.IsFalse(_pawn.RunningToDestination);
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new List<INetworkCommand>();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => ObjectId;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            if (command == null)
                return false;
            Commands.Add(command);
            return true;
        }
    }
}