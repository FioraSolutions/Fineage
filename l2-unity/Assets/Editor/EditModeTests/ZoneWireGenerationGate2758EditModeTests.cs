using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2758 CL-4b: wire-generation apply gates.</summary>
public sealed class ZoneWireGenerationGate2758EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic;

    NetSession _session;
    MethodInfo _applyMoveState;
    MethodInfo _applyEntityDespawn;
    MethodInfo _applyEntitySpawn;
    MethodInfo _applyAttackState;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        ZoneWireGenerationDropLog.Reset();
        ZoneWireGenerationGateApplyProbe.Reset();
        NetSession.EntitySpawnZeroGenerationRejectCountForTests = 0;
        _session = new GameObject("net-session-wire-gate").AddComponent<NetSession>();
        _applyMoveState = typeof(NetSession).GetMethod("ApplyMoveState", InstanceAny);
        _applyEntityDespawn = typeof(NetSession).GetMethod("ApplyEntityDespawn", InstanceAny);
        _applyEntitySpawn = typeof(NetSession).GetMethod("ApplyEntitySpawn", InstanceAny);
        _applyAttackState = typeof(NetSession).GetMethod("ApplyAttackState", InstanceAny);
        Assert.IsNotNull(_applyMoveState);
        Assert.IsNotNull(_applyEntityDespawn);
        Assert.IsNotNull(_applyEntitySpawn);
        Assert.IsNotNull(_applyAttackState);
        SetMoveApplyCount(0);
    }

    [TearDown]
    public void TearDown()
    {
        if (_session != null)
            Object.DestroyImmediate(_session.gameObject);
        ZoneWireEntityRegistry.Clear();
        ZoneWireGenerationDropLog.Reset();
        ZoneWireGenerationGateApplyProbe.Reset();
    }

    [Test]
    public void MoveState_stale_wire_generation_does_not_apply()
    {
        const int objectId = 88001;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 10);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        var stale = new MoveStateMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = 9,
            OriginX = 1,
            DestX = 2,
        };

        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop MoveState"));
        _applyMoveState.Invoke(_session, new object[] { stale });
        Assert.AreEqual(0, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
        Assert.AreEqual(0, GetMoveApplyCount());

        var current = new MoveStateMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = 10,
            OriginX = 1,
            DestX = 3,
        };
        _applyMoveState.Invoke(_session, new object[] { current });
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
        Assert.AreEqual(1, GetMoveApplyCount());
    }

    [Test]
    public void EntityDespawn_stale_generation_keeps_current_occupied()
    {
        const int objectId = 88002;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 5);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        var stale = new EntityDespawnMsg { EntityValue = (ulong)objectId, EntityGeneration = 4 };
        _applyEntityDespawn.Invoke(_session, new object[] { stale });
        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out _));

        var current = new EntityDespawnMsg { EntityValue = (ulong)objectId, EntityGeneration = 5 };
        _applyEntityDespawn.Invoke(_session, new object[] { current });
        Assert.False(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out _));
    }

    [Test]
    public void EntitySpawn_zero_generation_does_not_register_slot()
    {
        var spawn = new EntitySpawnMsg
        {
            EntityValue = 99001,
            EntityGeneration = 0,
            Kind = EntityKindNet.Npc,
            TemplateId = 20001,
            MaxHp = 100,
            PAtkSpd = 300,
            MAtkSpd = 333,
            RunSpeed = 50f,
            WalkSpeed = 25f,
            Rhand = 0,
            Lhand = 0,
        };

        LogAssert.Expect(LogType.Error, new Regex("\\[WireGen\\] drop EntitySpawn.*ZeroGeneration"));
        _applyEntitySpawn.Invoke(_session, new object[] { spawn });
        Assert.AreEqual(1, NetSession.EntitySpawnZeroGenerationRejectCountForTests);
        Assert.False(ZoneWireEntityRegistry.HasSlot(99001));
    }

    [Test]
    public void AttackState_stale_target_still_plays_attacker_swing_without_damage()
    {
        const int attacker = 88010;
        const int target = 88011;
        ZoneWireEntityRegistry.NoteWirePresence(attacker, 3);
        ZoneWireEntityRegistry.NoteWirePresence(target, 7);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(attacker);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(target);

        var attack = new AttackStateMsg
        {
            AttackerValue = (ulong)attacker,
            AttackerGeneration = 3,
            TargetValue = (ulong)target,
            TargetGeneration = 6,
            Damage = 250,
            Flags = 0,
        };

        _applyAttackState.Invoke(_session, new object[] { attack });
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
        Assert.NotNull(_session.LastAttackAppliedForTests);
        Assert.AreEqual(0, _session.LastAttackAppliedForTests.Damage);
        Assert.AreNotEqual(0, _session.LastAttackAppliedForTests.Flags & 0x80);
    }

    [Test]
    public void StatusUpdate_current_generation_applies_before_world_entity_exists()
    {
        const int objectId = 88020;
        const uint gen = 4;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, gen);

        var status = new StatusUpdateNetMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = gen,
            AttributeIds = new[] { (int)StatusUpdate.AttributeType.CUR_HP },
            Values = new[] { 321 },
        };

        MethodInfo applyStatus = typeof(NetSession).GetMethod("ApplyStatusUpdate", InstanceAny);
        applyStatus.Invoke(_session, new object[] { status });
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);

        var stale = status;
        stale.EntityGeneration = gen - 1;
        ZoneWireGenerationGateApplyProbe.Reset();
        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop StatusUpdate"));
        applyStatus.Invoke(_session, new object[] { stale });
        Assert.AreEqual(0, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
    }

    int GetMoveApplyCount() =>
        (int)_session.GetType().GetProperty("MoveStateApplyCountForTests", InstanceAny).GetValue(_session);

    void SetMoveApplyCount(int value) =>
        _session.GetType().GetProperty("MoveStateApplyCountForTests", InstanceAny).SetValue(_session, value);
}