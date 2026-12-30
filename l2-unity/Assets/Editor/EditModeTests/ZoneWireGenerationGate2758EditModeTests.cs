using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2758 CL-4b: stale MoveState must not advance apply counter.</summary>
public sealed class ZoneWireGenerationGate2758EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic;

    NetSession _session;
    MethodInfo _applyMoveState;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        _session = new GameObject("net-session-wire-gate").AddComponent<NetSession>();
        _applyMoveState = typeof(NetSession).GetMethod("ApplyMoveState", InstanceAny);
        Assert.IsNotNull(_applyMoveState);
        SetMoveApplyCount(0);
    }

    [TearDown]
    public void TearDown()
    {
        if (_session != null)
            Object.DestroyImmediate(_session.gameObject);
        ZoneWireEntityRegistry.Clear();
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

        LogAssert.Expect(LogType.Error, new Regex("\\[WireGen\\] drop MoveState"));
        _applyMoveState.Invoke(_session, new object[] { stale });
        Assert.AreEqual(0, GetMoveApplyCount());

        var current = new MoveStateMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = 10,
            OriginX = 1,
            DestX = 3,
        };
        _applyMoveState.Invoke(_session, new object[] { current });
        Assert.AreEqual(1, GetMoveApplyCount());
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

        MethodInfo apply = typeof(NetSession).GetMethod("ApplyEntitySpawn", InstanceAny);
        Assert.IsNotNull(apply);
        apply.Invoke(_session, new object[] { spawn });
        Assert.False(ZoneWireEntityRegistry.HasSlot(99001));
    }

    int GetMoveApplyCount() =>
        (int)_session.GetType().GetProperty("MoveStateApplyCountForTests", InstanceAny).GetValue(_session);

    void SetMoveApplyCount(int value) =>
        _session.GetType().GetProperty("MoveStateApplyCountForTests", InstanceAny).SetValue(_session, value);
}