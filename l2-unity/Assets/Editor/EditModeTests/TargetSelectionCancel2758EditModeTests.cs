using System;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2758 CL-1: local target disappearance must not echo RequestTargetCanceld; zone TargetUnselected
/// must match the cleared object id when the apply queue runs.
/// </summary>
public sealed class TargetSelectionCancel2758EditModeTests
{
    const int MobA = 2001;
    const int MobB = 2002;
    const int PlayerId = 100;

    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    RecordingZoneTransport _transport;
    IZoneTransport _previousTransport;
    PacketApplyQueue _previousQueue;
    TargetManager _targets;
    GameObject _tmGo;
    GameObject _playerGo;
    GameObject _mobGo;
    StubSpawned _spawned;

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

    sealed class StubSpawned : ISpawnedEntities
    {
        readonly Dictionary<int, Entity> _byId = new();

        public void Register(Entity entity)
        {
            if (entity?.Identity != null)
                _byId[entity.Identity.Id] = entity;
        }

        public void Unregister(int objectId) => _byId.Remove(objectId);

        public Entity Find(int objectId) => _byId.TryGetValue(objectId, out Entity entity) ? entity : null;

        public void ForEach(Action<Entity> visit)
        {
            foreach (Entity entity in _byId.Values)
                visit(entity);
        }
    }

    sealed class DeferredPump : IMainThreadApplyPump
    {
        readonly List<Action> _pending = new();

        public void QueueOnMainThread(Action action) => _pending.Add(action);

        public void Flush()
        {
            foreach (Action action in _pending)
                action();
            _pending.Clear();
        }
    }

    sealed class LateBoundTargets : ILateBound<TargetManager>
    {
        public TargetManager Value { get; set; }
    }

    [SetUp]
    public void SetUp()
    {
        _previousTransport = ZoneCommands.Transport;
        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);

        _previousQueue = GetQueueField();
        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));

        _spawned = new StubSpawned();
        _tmGo = new GameObject("TargetManager2758");
        _targets = _tmGo.AddComponent<TargetManager>();
        SetField(_targets, "_spawned", _spawned);

        _playerGo = new GameObject("LocalPlayer2758");
        PlayerEntity player = _playerGo.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = PlayerId };
        DomainPacketServices.Bind(localPlayer: player);
        ControllerPacketServices.Bind(targets: _targets);
        TargetPacketServices.Bind(targets: _targets);

        _mobGo = new GameObject("MobA2758");
        MonsterEntity mob = _mobGo.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = MobA, Name = "Keltir" };
        _spawned.Register(mob);
    }

    [TearDown]
    public void TearDown()
    {
        CastLease.Clear();
        MagicSkillPresentation.EndSession();
        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
        else
            ZoneCommands.Clear();
        QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);
        DomainPacketServices.Bind(localPlayer: null);
        ControllerPacketServices.Bind(targets: null);
        TargetPacketServices.Bind(targets: null);
        if (_tmGo != null)
            UnityEngine.Object.DestroyImmediate(_tmGo);
        if (_playerGo != null)
            UnityEngine.Object.DestroyImmediate(_playerGo);
        if (_mobGo != null)
            UnityEngine.Object.DestroyImmediate(_mobGo);
    }

    [Test]
    public void Despawn_SetActive_false_sends_no_RequestTargetCanceld()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");
        _mobGo.SetActive(false);

        InvokeUpdate();

        Assert.AreEqual(0, CountTargetCancels());
        Assert.AreEqual(-1, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Despawn_catalog_miss_sends_no_RequestTargetCanceld()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");
        _spawned.Unregister(MobA);

        InvokeUpdate();

        Assert.AreEqual(0, CountTargetCancels());
        Assert.AreEqual(-1, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Destroyed_transform_clears_silently_with_no_cancel()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");
        UnityEngine.Object.DestroyImmediate(_mobGo);
        _mobGo = null;

        InvokeUpdate();

        Assert.AreEqual(0, CountTargetCancels());
        Assert.AreEqual(-1, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void NextTargetById_missing_entity_sends_no_cancel()
    {
        _targets.NextTargetById(919191, "#ffffff");
        Assert.AreEqual(0, CountTargetCancels());
        Assert.AreEqual(-1, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Explicit_ClearTarget_sends_RequestTargetCanceld()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");
        _transport.Commands.Clear();

        _targets.ClearTarget();

        Assert.AreEqual(1, CountTargetCancels());
    }

    [Test]
    public void Zone_queue_selected_A_then_unselected_A_clears_target()
    {
        (DeferredPump pump, CombatTargetApplyService apply) = BindDeferredApply();

        apply.ApplyMyTargetSelected(MyTargetSelectDto.FromNet(MobA, 0));
        apply.ClearTargetFromZone(MobA);
        pump.Flush();

        Assert.AreEqual(-1, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Zone_queue_unselected_A_then_selected_A_keeps_A()
    {
        (DeferredPump pump, CombatTargetApplyService apply) = BindDeferredApply();

        apply.ClearTargetFromZone(MobA);
        apply.ApplyMyTargetSelected(MyTargetSelectDto.FromNet(MobA, 0));
        pump.Flush();

        Assert.AreEqual(MobA, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Zone_queue_clear_A_while_B_selected_keeps_B()
    {
        GameObject mobBGo = new GameObject("MobB2758");
        try
        {
            MonsterEntity mobB = mobBGo.AddComponent<MonsterEntity>();
            mobB.Identity = new EntityIdentity { Id = MobB, Name = "Wolf" };
            _spawned.Register(mobB);

            (DeferredPump pump, CombatTargetApplyService apply) = BindDeferredApply();

            apply.ApplyMyTargetSelected(MyTargetSelectDto.FromNet(MobB, 0));
            apply.ClearTargetFromZone(MobA);
            pump.Flush();

            Assert.AreEqual(MobB, _targets.CurrentTargetObjectId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mobBGo);
        }
    }

    [Test]
    public void TargetUnselected_zero_id_is_ignored_silently()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");

        bool cleared = _targets.TryClearTargetSilentlyIfMatches(0);

        Assert.IsFalse(cleared);
        Assert.AreEqual(MobA, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void TargetUnselected_negative_id_logs_error_and_is_ignored()
    {
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");

        LogAssert.Expect(LogType.Error,
            "[TargetManager] TargetUnselected ignored: cleared target object id -7 is invalid.");

        bool cleared = _targets.TryClearTargetSilentlyIfMatches(-7);

        Assert.IsFalse(cleared);
        Assert.AreEqual(MobA, _targets.CurrentTargetObjectId);
    }

    [Test]
    public void Escape_during_cast_then_mob_despawn_sends_exactly_one_cancel()
    {
        CastLease.Begin(PlayerId, 60_000);
        _targets.SetTarget(new ObjectData(_mobGo), "#ffffff");
        _transport.Commands.Clear();

        GameObject uiGo = new GameObject("L2GameUI2758EscCast");
        try
        {
            L2GameUI ui = uiGo.AddComponent<L2GameUI>();
            typeof(L2GameUI).GetMethod("Awake", Priv)?.Invoke(ui, null);
            SystemUIPacketServices.Bind(ui: ui);

            MethodInfo escape = typeof(L2GameUI).GetMethod("OnEscape", Priv);
            escape.Invoke(ui, null);

            Assert.AreEqual(1, CountTargetCancels(), "Esc during cast must send one RequestTargetCanceld");

            _spawned.Unregister(MobA);
            InvokeUpdate();

            Assert.AreEqual(1, CountTargetCancels(), "Despawn after Esc cancel must not send another cancel");
        }
        finally
        {
            SystemUIPacketServices.Bind(ui: null);
            UnityEngine.Object.DestroyImmediate(uiGo);
        }
    }

    (DeferredPump pump, CombatTargetApplyService apply) BindDeferredApply()
    {
        DeferredPump pump = new DeferredPump();
        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(pump));
        var lateBound = new LateBoundTargets { Value = _targets };
        var apply = new CombatTargetApplyService(lateBound);
        return (pump, apply);
    }

    void InvokeUpdate() =>
        typeof(TargetManager).GetMethod("Update", Priv)?.Invoke(_targets, null);

    int CountTargetCancels()
    {
        int count = 0;
        foreach (INetworkCommand command in _transport.Commands)
        {
            if (command is RequestTargetCanceldCommand)
                count++;
        }
        return count;
    }

    static PacketApplyQueue GetQueueField() =>
        (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    static void SetField(object target, string fieldName, object value)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail("Field " + fieldName + " not found on " + target.GetType().Name);
    }
}