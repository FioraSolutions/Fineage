using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2758 CL-4b: decoder → apply wire-generation table.</summary>
public sealed class ZoneWireGenerationGatePacketTable2758EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic;
    const int ObjectId = 77001;
    const uint CurrentGen = 10;
    const uint StaleGen = 9;

    NetSession _session;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        ZoneWireGenerationDropLog.Reset();
        ZoneWireGenerationGateApplyProbe.Reset();
        _session = new GameObject("net-session-wire-table").AddComponent<NetSession>();
        ZoneWireEntityRegistry.NoteWirePresence(ObjectId, CurrentGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(ObjectId);
    }

    [TearDown]
    public void TearDown()
    {
        if (_session != null)
            UnityEngine.Object.DestroyImmediate(_session.gameObject);
        ZoneWireEntityRegistry.Clear();
    }

    static ZoneApplyPacket Decode(ushort opcode, byte[] payload)
    {
        var envelope = new PacketEnvelope { Opcode = opcode, Payload = payload };
        return NetZonePacketDecoder.Decode(envelope);
    }

    void AssertDeltaRow(string logName, Action<uint> apply)
    {
        ZoneWireGenerationGateApplyProbe.Reset();
        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop " + Regex.Escape(logName)));
        apply(StaleGen);
        Assert.AreEqual(0, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);

        ZoneWireGenerationGateApplyProbe.Reset();
        apply(CurrentGen);
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
    }

    void AssertPresenceRow(string logName, Action<uint> apply)
    {
        ZoneWireGenerationGateApplyProbe.Reset();
        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop " + Regex.Escape(logName)));
        apply(StaleGen);
        Assert.AreEqual(0, ZoneWireGenerationGateApplyProbe.PresenceRefreshApplies);

        ZoneWireGenerationGateApplyProbe.Reset();
        apply(CurrentGen);
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.PresenceRefreshApplies);
    }

    [Test]
    public void MoveState_decoder_to_apply()
    {
        AssertDeltaRow("MoveState", gen =>
        {
            var msg = new MoveStateMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                OriginX = 1,
                DestX = 2,
            };
            msg = (MoveStateMsg)Decode(NetOpcode.MoveState, NetCodec.EncodeMoveState(msg)).Body;
            typeof(NetSession).GetMethod("ApplyMoveState", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void ChangeMoveType_decoder_to_apply()
    {
        AssertDeltaRow("ChangeMoveType", gen =>
        {
            var msg = new ChangeMoveTypeNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                Running = true,
                RunSpeed = 100f,
                WalkSpeed = 50f,
            };
            msg = (ChangeMoveTypeNetMsg)Decode(NetOpcode.ChangeMoveType, NetCodec.EncodeChangeMoveType(msg)).Body;
            NetShortCutReceiver.ApplyChangeMoveType(msg);
        });
    }

    [Test]
    public void PositionCorrection_decoder_to_apply()
    {
        AssertDeltaRow("PositionCorrection", gen =>
        {
            var msg = new PositionCorrectionMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                X = 1,
                Y = 2,
                Z = 3,
            };
            msg = (PositionCorrectionMsg)Decode(NetOpcode.PositionCorrection, NetCodec.EncodePositionCorrection(msg)).Body;
            typeof(NetSession).GetMethod("ApplyCorrection", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void ChangeWaitType_decoder_to_apply()
    {
        AssertDeltaRow("ChangeWaitType", gen =>
        {
            var msg = new ChangeWaitTypeNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                WaitType = 0,
            };
            msg = (ChangeWaitTypeNetMsg)Decode(NetOpcode.ChangeWaitType, NetCodec.EncodeChangeWaitType(msg)).Body;
            typeof(NetSession).GetMethod("ApplyChangeWaitType", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void SocialAction_decoder_to_apply()
    {
        AssertDeltaRow("SocialAction", gen =>
        {
            var msg = new SocialActionNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                ActionId = 2,
            };
            msg = (SocialActionNetMsg)Decode(NetOpcode.SocialAction, NetCodec.EncodeSocialAction(msg)).Body;
            typeof(NetSession).GetMethod("ApplySocialAction", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void EntityDie_decoder_to_apply()
    {
        AssertDeltaRow("EntityDie", gen =>
        {
            var msg = new EntityDieMsg { EntityValue = (ulong)ObjectId, EntityGeneration = gen };
            msg = (EntityDieMsg)Decode(NetOpcode.EntityDie, NetCodec.EncodeEntityDie(msg)).Body;
            typeof(NetSession).GetMethod("ApplyEntityDie", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void StatusUpdate_decoder_to_apply()
    {
        AssertDeltaRow("StatusUpdate", gen =>
        {
            var msg = new StatusUpdateNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                AttributeIds = new[] { (int)StatusUpdate.AttributeType.CUR_HP },
                Values = new[] { 100 },
            };
            msg = (StatusUpdateNetMsg)Decode(NetOpcode.StatusUpdate, NetCodec.EncodeStatusUpdate(msg)).Body;
            typeof(NetSession).GetMethod("ApplyStatusUpdate", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void AutoAttackStart_decoder_to_apply()
    {
        AssertDeltaRow("AutoAttackStart", gen =>
        {
            var msg = new AttackStanceNetMsg { EntityValue = (ulong)ObjectId, EntityGeneration = gen };
            msg = (AttackStanceNetMsg)Decode(NetOpcode.AutoAttackStart, NetCodec.EncodeAttackStance(msg)).Body;
            typeof(NetSession).GetMethod("ApplyAutoAttackStart", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void AutoAttackStop_decoder_to_apply()
    {
        AssertDeltaRow("AutoAttackStop", gen =>
        {
            var msg = new AttackStanceNetMsg { EntityValue = (ulong)ObjectId, EntityGeneration = gen };
            msg = (AttackStanceNetMsg)Decode(NetOpcode.AutoAttackStop, NetCodec.EncodeAttackStance(msg)).Body;
            typeof(NetSession).GetMethod("ApplyAutoAttackStop", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void AttackState_decoder_to_apply_attacker_gate()
    {
        int attacker = ObjectId;
        int target = ObjectId + 1;
        ZoneWireEntityRegistry.NoteWirePresence(target, CurrentGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(target);

        ZoneWireGenerationGateApplyProbe.Reset();
        var staleAttacker = new AttackStateMsg
        {
            AttackerValue = (ulong)attacker,
            AttackerGeneration = StaleGen,
            TargetValue = (ulong)target,
            TargetGeneration = CurrentGen,
            Damage = 10,
        };
        staleAttacker = (AttackStateMsg)Decode(NetOpcode.AttackState, NetCodec.EncodeAttackState(staleAttacker)).Body;
        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop AttackState"));
        typeof(NetSession).GetMethod("ApplyAttackState", InstanceAny)
            .Invoke(_session, new object[] { staleAttacker });
        Assert.AreEqual(0, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
        Assert.AreEqual(
            1,
            ZoneWireGenerationDropLog.GetSessionDropCount(
                "AttackState",
                ZoneWireGenerationGate.Relation.Stale));

        ZoneWireGenerationGateApplyProbe.Reset();
        var current = new AttackStateMsg
        {
            AttackerValue = (ulong)attacker,
            AttackerGeneration = CurrentGen,
            TargetValue = (ulong)target,
            TargetGeneration = CurrentGen,
            Damage = 10,
        };
        current = (AttackStateMsg)Decode(NetOpcode.AttackState, NetCodec.EncodeAttackState(current)).Body;
        typeof(NetSession).GetMethod("ApplyAttackState", InstanceAny).Invoke(_session, new object[] { current });
        Assert.AreEqual(1, ZoneWireGenerationGateApplyProbe.EntityDeltaApplies);
    }

    [Test]
    public void DropItem_decoder_to_apply()
    {
        AssertPresenceRow("DropItem", gen =>
        {
            var msg = new DropItemNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                ItemId = 57,
                Count = 1,
                X = 1,
                Y = 2,
                Z = 3,
            };
            msg = (DropItemNetMsg)Decode(NetOpcode.DropItem, NetCodec.EncodeDropItem(msg)).Body;
            typeof(NetSession).GetMethod("ApplyDropItem", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void PlayerStats_decoder_to_apply()
    {
        AssertPresenceRow("PlayerStats", gen =>
        {
            var msg = new PlayerStatsMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                Level = 10,
                MaxHp = 500,
            };
            msg = (PlayerStatsMsg)Decode(NetOpcode.PlayerStats, NetCodec.EncodePlayerStats(msg)).Body;
            typeof(NetSession).GetMethod("ApplyPlayerStats", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void UserInfo_decoder_to_apply()
    {
        AssertPresenceRow("UserInfo", gen =>
        {
            var msg = new UserInfoNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
                Name = "Test",
                ClassId = (int)ClassId.FIGHTER,
            };
            msg = (UserInfoNetMsg)Decode(NetOpcode.UserInfo, NetCodec.EncodeUserInfo(msg)).Body;
            typeof(NetSession).GetMethod("ApplyUserInfo", InstanceAny).Invoke(_session, new object[] { msg });
        });
    }

    [Test]
    public void EtcStatusUpdate_decoder_to_apply()
    {
        AssertPresenceRow("EtcStatusUpdate", gen =>
        {
            var msg = new EtcStatusUpdateNetMsg
            {
                EntityValue = (ulong)ObjectId,
                EntityGeneration = gen,
            };
            msg = (EtcStatusUpdateNetMsg)Decode(NetOpcode.EtcStatusUpdate, NetCodec.EncodeEtcStatusUpdate(msg)).Body;
            NetShortCutReceiver.ApplyEtcStatus(msg);
        });
    }

    [Test]
    public void EntityDespawn_decoder_to_apply()
    {
        var stale = new EntityDespawnMsg { EntityValue = (ulong)ObjectId, EntityGeneration = StaleGen };
        stale = (EntityDespawnMsg)Decode(NetOpcode.EntityDespawn, NetCodec.EncodeEntityDespawn(stale)).Body;
        LogAssert.Expect(LogType.Warning, new Regex("\\[WireGen\\] drop EntityDespawn"));
        typeof(NetSession).GetMethod("ApplyEntityDespawn", InstanceAny).Invoke(_session, new object[] { stale });
        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(ObjectId, out _));

        var current = new EntityDespawnMsg { EntityValue = (ulong)ObjectId, EntityGeneration = CurrentGen };
        current = (EntityDespawnMsg)Decode(NetOpcode.EntityDespawn, NetCodec.EncodeEntityDespawn(current)).Body;
        typeof(NetSession).GetMethod("ApplyEntityDespawn", InstanceAny).Invoke(_session, new object[] { current });
        Assert.False(ZoneWireEntityRegistry.TryGetCurrentHandle(ObjectId, out _));
    }

    [Test]
    public void EntitySpawn_zero_generation_decoder_to_apply_rejected()
    {
        var spawn = new EntitySpawnMsg
        {
            EntityValue = (ulong)(ObjectId + 100),
            EntityGeneration = 0,
            Kind = EntityKindNet.Npc,
            TemplateId = 20001,
            MaxHp = 100,
            PAtkSpd = 300,
            MAtkSpd = 333,
            RunSpeed = 50f,
            WalkSpeed = 25f,
        };
        spawn = (EntitySpawnMsg)Decode(NetOpcode.EntitySpawn, NetCodec.EncodeEntitySpawn(spawn)).Body;
        LogAssert.Expect(LogType.Error, new Regex("\\[WireGen\\] drop EntitySpawn.*ZeroGeneration"));
        typeof(NetSession).GetMethod("ApplyEntitySpawn", InstanceAny).Invoke(_session, new object[] { spawn });
        Assert.AreEqual(
            1,
            ZoneWireGenerationDropLog.GetSessionDropCount(
                "EntitySpawn",
                ZoneWireGenerationGate.Relation.ZeroGeneration));
        Assert.False(ZoneWireEntityRegistry.HasSlot(ObjectId + 100));
    }
}