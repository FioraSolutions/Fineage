using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>CL-2 (#2758): AttackRequest <c>Forced</c> tail from Ctrl capture on commands, not attack latch.</summary>
public sealed class AttackRequestForcedWireEditModeTests
{
    const int TargetId = 42_001;

    ClickActionCommand _lastCommand;
    byte[] _lastPayload;
    IZoneTransport _previousTransport;
    TargetManager _targets;
    GameObject _targetsGo;
    bool? _previousFocusTest;

    [SetUp]
    public void SetUp()
    {
        _lastCommand = null;
        _lastPayload = null;
        _previousFocusTest = GameCtrl.ApplicationFocusedForTests;
        GameCtrl.ApplicationFocusedForTests = true;
        NetCommandSender.EncodedAttackRequestObserverForTests = bytes => _lastPayload = bytes;
        _previousTransport = ZoneCommands.Transport;
        ZoneCommands.Bind(new RecordingTransport(cmd =>
        {
            if (cmd is ClickActionCommand click)
                _lastCommand = click;
        }));
        _targetsGo = new GameObject("TargetManager");
        _targets = _targetsGo.AddComponent<TargetManager>();
        ControllerPacketServices.Bind(targets: _targets);
        TargetPacketServices.Bind(_targets);
        ActionPacketServices.Bind(targets: _targets);
        InputSystem.RemoveAllDevices();
    }

    [TearDown]
    public void TearDown()
    {
        NetCommandSender.EncodedAttackRequestObserverForTests = null;
        GameCtrl.ApplicationFocusedForTests = _previousFocusTest;
        DomainPacketServices.LocalPlayer = null;
        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
        else
            ZoneCommands.Clear();
        if (_targetsGo != null)
            Object.DestroyImmediate(_targetsGo);
        InputSystem.RemoveAllDevices();
    }

    [Test]
    public void Pre_fix_sender_omitted_forced_tail_simulates_origin_dev_four_byte_frame()
    {
        byte[] legacy = NetCodec.EncodeAttackRequest(new AttackRequestNetMsg { TargetObjectId = TargetId });
        Assert.AreEqual(4, legacy.Length,
            "origin/dev client built AttackRequest without Forced — server decodes legacy as forced=true");
    }

    [Test]
    public void Repeated_click_with_attack_latch_encodes_forced_zero()
    {
        var sender = new NetCommandSender(() => null, () => 1);
        sender.SendAttackRequestAsync(TargetId, forced: false).GetAwaiter().GetResult();
        Assert.NotNull(_lastPayload);
        Assert.AreEqual(5, _lastPayload.Length);
        Assert.AreEqual(0, _lastPayload[4]);
    }

    [Test]
    public void Ctrl_click_encodes_forced_one()
    {
        var sender = new NetCommandSender(() => null, () => 1);
        sender.SendAttackRequestAsync(TargetId, forced: true).GetAwaiter().GetResult();
        Assert.AreEqual(1, _lastPayload[4]);
    }

    [Test]
    public void ClickManager_captures_simulated_ctrl_on_click_command()
    {
        PressCtrl();

        var clickGo = new GameObject("ClickManagerTest");
        var click = clickGo.AddComponent<ClickManager>();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            WireLocalPlayerSelected(targetGo);
            SetPrivateField(click, "_targetObjectData", new ObjectData(targetGo));
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");
            _targets.SetAttackTarget();

            click.OnClickOnEntity();

            Assert.NotNull(_lastCommand);
            Assert.IsTrue(_lastCommand.ForceAttackWire, "Ctrl must be captured when the click command is created");
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(clickGo);
        }
    }

    [Test]
    public void ClickManager_plain_repeat_click_without_ctrl_sends_forceAttackWire_false()
    {
        var clickGo = new GameObject("ClickManagerTest");
        var click = clickGo.AddComponent<ClickManager>();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            WireLocalPlayerSelected(targetGo);
            SetPrivateField(click, "_targetObjectData", new ObjectData(targetGo));
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");
            _targets.SetAttackTarget();

            click.OnClickOnEntity();

            Assert.NotNull(_lastCommand);
            Assert.IsFalse(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(clickGo);
        }
    }

    [Test]
    public void Attack_hotkey_without_ctrl_uses_forceAttackWire_false()
    {
        var attack = new AttackAction();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            attack.Bind(_targets);
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");

            attack.UseAction();

            Assert.NotNull(_lastCommand);
            Assert.IsFalse(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
        }
    }

    [Test]
    public void Attack_hotkey_with_ctrl_uses_forceAttackWire_true()
    {
        PressCtrl();

        var attack = new AttackAction();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            attack.Bind(_targets);
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");

            attack.UseAction();

            Assert.NotNull(_lastCommand);
            Assert.IsTrue(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
        }
    }

    [Test]
    public void Chat_attackforce_sends_true_even_when_ctrl_not_held()
    {
        var targetGo = CreateAttackableMonster(TargetId);
        var actionsGo = new GameObject("PlayerActions");
        var actions = actionsGo.AddComponent<PlayerActions>();
        ShortcutPacketServices.Bind(actions: actions);
        try
        {
            BindAttackOnPlayerActions(actions, _targets);
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");

            actions.UseAttackAction(wireForceAttack: true);

            Assert.NotNull(_lastCommand);
            Assert.IsTrue(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(actionsGo);
        }
    }

    [Test]
    public void Chat_attack_sends_false_even_when_ctrl_is_held()
    {
        PressCtrl();

        var targetGo = CreateAttackableMonster(TargetId);
        var actionsGo = new GameObject("PlayerActions");
        var actions = actionsGo.AddComponent<PlayerActions>();
        ShortcutPacketServices.Bind(actions: actions);
        try
        {
            BindAttackOnPlayerActions(actions, _targets);
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");

            actions.UseAttackAction(wireForceAttack: false);

            Assert.NotNull(_lastCommand);
            Assert.IsFalse(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(actionsGo);
        }
    }

    [Test]
    public void Assist_style_click_with_attack_latch_still_sends_forceAttackWire_false()
    {
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");
            _targets.SetAttackTarget();

            var l2jpos = targetGo.GetComponent<EntityIdentity>().GetL2jPos();
            ZoneCommands.Send(new ClickActionCommand(
                TargetId, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, forceAttackWire: false));

            Assert.NotNull(_lastCommand);
            Assert.IsFalse(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
        }
    }

    [Test]
    public void Stored_forceAttackWire_survives_ctrl_release_before_transport_send()
    {
        var cmd = new ClickActionCommand(TargetId, 0, 0, 0, 0, forceAttackWire: true);
        PressCtrl();
        ReleaseCtrl();

        var sender = new NetCommandSender(() => null, () => 1);
        sender.SendAttackRequestAsync(TargetId, cmd.ForceAttackWire).GetAwaiter().GetResult();
        Assert.AreEqual(1, _lastPayload[4]);
    }

    [Test]
    public void Window_focus_loss_forces_next_plain_click_to_send_forced_zero()
    {
        GameCtrl.ApplicationFocusedForTests = false;
        PressCtrl();

        var clickGo = new GameObject("ClickManagerTest");
        var click = clickGo.AddComponent<ClickManager>();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            WireLocalPlayerSelected(targetGo);
            SetPrivateField(click, "_targetObjectData", new ObjectData(targetGo));
            click.OnClickOnEntity();
            Assert.IsFalse(_lastCommand.ForceAttackWire);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(clickGo);
        }
    }

    [Test]
    public void Outbound_attack_intent_does_not_set_local_IsAttack_before_server_swing()
    {
        var playerGo = new GameObject("LocalPlayer");
        var player = playerGo.AddComponent<PlayerEntity>();
        DomainPacketServices.LocalPlayer = player;
        player.IsAttack = false;

        var attack = new AttackAction();
        var targetGo = CreateAttackableMonster(TargetId);
        try
        {
            attack.Bind(_targets);
            _targets.SetTarget(new ObjectData(targetGo), "#ffffff");

            attack.UseAction(wireForceAttack: false);
            Assert.IsFalse(player.IsAttack, "client must not predict swing on TX; server AttackState drives IsAttack");
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(playerGo);
        }
    }

    static void PressCtrl()
    {
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        using (StateEvent.From(keyboard, out InputEventPtr eventPtr))
        {
            keyboard.leftCtrlKey.WriteValueIntoEvent(1f, eventPtr);
            InputSystem.QueueEvent(eventPtr);
        }

        InputSystem.Update();
    }

    static void ReleaseCtrl()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        using (StateEvent.From(keyboard, out InputEventPtr eventPtr))
        {
            keyboard.leftCtrlKey.WriteValueIntoEvent(0f, eventPtr);
            InputSystem.QueueEvent(eventPtr);
        }

        InputSystem.Update();
    }

    static void WireLocalPlayerSelected(GameObject targetGo)
    {
        var selfGo = new GameObject("Self");
        var self = selfGo.AddComponent<PlayerEntity>();
        var id = targetGo.GetComponent<EntityIdentity>();
        self.TargetId = id.Id;
        DomainPacketServices.LocalPlayer = self;
    }

    static GameObject CreateAttackableMonster(int objectId)
    {
        var go = new GameObject("Monster");
        var identity = go.AddComponent<EntityIdentity>();
        identity.Id = objectId;
        go.AddComponent<MonsterEntity>();
        return go;
    }

    static void BindAttackOnPlayerActions(PlayerActions actions, TargetManager targets)
    {
        var dict = GetPrivateField(actions, "_actions") as Dictionary<ActionType, L2Action>;
        Assert.NotNull(dict);
        Assert.IsTrue(dict.TryGetValue(ActionType.Attack, out L2Action action));
        ((AttackAction)action).Bind(targets);
    }

    static void SetPrivateField(object instance, string fieldName, object value)
    {
        FieldInfo field = instance.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field, fieldName);
        field.SetValue(instance, value);
    }

    static object GetPrivateField(object instance, string fieldName)
    {
        FieldInfo field = instance.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field, fieldName);
        return field.GetValue(instance);
    }

    sealed class RecordingTransport : IZoneTransport
    {
        readonly System.Action<INetworkCommand> _onSend;

        public RecordingTransport(System.Action<INetworkCommand> onSend) => _onSend = onSend;

        public bool Connected => true;
        public bool HasSession => false;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.InWorld;
        public int SessionObjectId => 0;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            _onSend(command);
            return true;
        }

        public void BeginSession(string account, string password) { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }
        public void Disconnect() { }
        public void ReleaseSessionHost() { }
        public void NotifyDisconnected() { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public event System.Action OnDisconnected;
    }
}