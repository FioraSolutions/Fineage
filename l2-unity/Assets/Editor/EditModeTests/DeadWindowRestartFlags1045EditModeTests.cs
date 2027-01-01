using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>FIN-1045: <see cref="EntityDieMsg.RestartFlags"/> → <see cref="DieDto"/> → <see cref="DeadWindow"/> restart menu.</summary>
public sealed class DeadWindowRestartFlags1045EditModeTests
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    GameObject _deadGo;
    VisualElement _root;
    DeadWindow _dead;
    RecordingZoneTransport _transport;
    IZoneTransport _previousTransport;
    DeadWindow _previousDead;

    [SetUp]
    public void SetUp()
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table != null)
            table.Initialize();

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/DeadWindow");
        Assert.IsNotNull(uxml, "DeadWindow.uxml must load");

        _root = new VisualElement { name = "DeadWindowTestRoot" };
        _deadGo = new GameObject("DeadWindow1045TestHost");
        _dead = _deadGo.AddComponent<DeadWindow>();

        _previousDead = GameWindowPacketServices.Dead;
        _previousTransport = ZoneCommands.Transport;
        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);
        GameWindowPacketServices.Bind(dead: _dead);
        ControllerPacketServices.Bind(dead: _dead);

        SetField(_dead, "_windowTemplate", uxml);
        typeof(DeadWindow).GetMethod("InitWindow", Any).Invoke(_dead, new object[] { _root });
        typeof(DeadWindow).GetMethod("WireRestartButtons", Any).Invoke(_dead, null);
        _dead.HideWindow();
    }

    [TearDown]
    public void TearDown()
    {
        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
        else
            ZoneCommands.Clear();

        GameWindowPacketServices.Bind(dead: _previousDead);
        ControllerPacketServices.Bind(dead: _previousDead);

        if (_deadGo != null)
            Object.DestroyImmediate(_deadGo);
    }

    [Test]
    public void FromEntityDie_preserves_wire_flags_and_supplies_village_when_tail_omits_it()
    {
        var msg = new EntityDieMsg { EntityValue = 42, RestartFlags = EntityDieMsg.RestartCastle };
        DieDto dto = DieDto.FromEntityDie(msg);
        Assert.AreEqual(42, dto.ObjectId);
        Assert.IsTrue(DieRestartMenu.ShowsVillage(dto.RestartFlags), "village must appear for acknowledged player deaths");
        Assert.IsTrue(DieRestartMenu.ShowsCastle(dto.RestartFlags));
        Assert.IsFalse(DieRestartMenu.ShowsClanHall(dto.RestartFlags));
    }

    [Test]
    public void ApplyRestartButtons_shows_only_flags_allowed_by_server()
    {
        int flags = DieRestartMenu.RestartVillage | EntityDieMsg.RestartClanHall | EntityDieMsg.RestartSiegeHq;
        var dto = DieDto.FromEntityDie(new EntityDieMsg { EntityValue = 1, RestartFlags = flags });

        _dead.ShowForDie(dto);

        AssertButtonVisible("VillageButton", true);
        AssertButtonVisible("ClanHallButton", true);
        AssertButtonVisible("CastleButton", false);
        AssertButtonVisible("SiegeHqButton", true);
        AssertButtonVisible("FixedButton", false);
    }

    [Test]
    public void Double_click_on_restart_button_sends_one_RequestRestartPoint()
    {
        var dto = DieDto.FromEntityDie(new EntityDieMsg
        {
            EntityValue = 1,
            RestartFlags = DieRestartMenu.RestartVillage
        });
        _dead.ShowForDie(dto);

        Button village = Panel().Q<Button>("VillageButton");
        Assert.IsNotNull(village);
        FireMouseUp(village);
        FireMouseUp(village);

        Assert.AreEqual(1, _transport.Commands.Count, "double click must not queue a second restart request");
        var cmd = _transport.Commands[0] as RequestRestartPointCommand;
        Assert.IsNotNull(cmd);
        Assert.AreEqual(ReviveRequestNetMsg.ReviveToVillage, cmd.Action);
    }

    [Test]
    public void PlayerWorldApply_OnRevive_hides_dead_window_including_skill_resurrection()
    {
        var dto = DieDto.FromEntityDie(new EntityDieMsg { EntityValue = 7, RestartFlags = DieRestartMenu.RestartVillage });
        _dead.ShowForDie(dto);
        Assert.IsTrue(_dead.IsWindowVisible);

        GameObject entityGo = new GameObject("revive-target");
        var entity = entityGo.AddComponent<PlayerEntity>();
        try
        {
            new PlayerWorldApply().OnRevive(entity, new ReviveDto { ObjectId = 7 });
        }
        finally
        {
            Object.DestroyImmediate(entityGo);
        }

        Assert.IsFalse(_dead.IsWindowVisible, "any revive path must close RestartMenuWnd");
    }

    static void FireMouseUp(VisualElement target)
    {
        using MouseUpEvent evt = MouseUpEvent.GetPooled();
        evt.target = target;
        target.SendEvent(evt);
    }

    void AssertButtonVisible(string name, bool visible)
    {
        Button button = Panel().Q<Button>(name);
        Assert.IsNotNull(button, name);
        DisplayStyle display = button.style.display.keyword != StyleKeyword.Null
            ? button.style.display.value
            : button.resolvedStyle.display;
        if (visible)
            Assert.AreNotEqual(DisplayStyle.None, display, name);
        else
            Assert.AreEqual(DisplayStyle.None, display, name);
    }

    VisualElement Panel() => (VisualElement)GetField(_dead, "_windowEle");

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, Any);
        Assert.IsNotNull(field, name);
        field.SetValue(target, value);
    }

    static object GetField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Any);
        Assert.IsNotNull(field, name);
        return field.GetValue(target);
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => 0;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event System.Action OnDisconnected;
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