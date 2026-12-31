using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#1824: EntitySpawn validation from wire decode through accept/reject.</summary>
public sealed class EntitySpawnWireValidate1824EditModeTests
{
    static EntitySpawnMsg ValidPlayer(int objectId = 5001)
    {
        return new EntitySpawnMsg
        {
            EntityValue = (ulong)objectId,
            Kind = EntityKindNet.Player,
            IsSelf = false,
            Name = "Peer",
            ClassId = (int)ClassId.FIGHTER,
            Race = (int)CharacterRace.Human,
            Sex = 0,
            MaxHp = 500,
            PAtkSpd = 300,
            MAtkSpd = 333,
            RunSpeed = 120f,
            WalkSpeed = 48f,
            Rhand = 0,
            Lhand = 0,
        };
    }

    static EntitySpawnMsg ValidNpc(int templateId = 20001, float run = 50f, float walk = 25f)
    {
        return new EntitySpawnMsg
        {
            EntityValue = 6001,
            Kind = EntityKindNet.Npc,
            TemplateId = templateId,
            ClassId = 0,
            Race = 0,
            MaxHp = 1000,
            PAtkSpd = 253,
            MAtkSpd = 333,
            RunSpeed = run,
            WalkSpeed = walk,
            Rhand = 0,
            Lhand = 0,
        };
    }

    static EntitySpawnMsg DecodeRoundTrip(EntitySpawnMsg source)
    {
        byte[] payload = NetCodec.EncodeEntitySpawn(source);
        var envelope = new PacketEnvelope { Opcode = NetOpcode.EntitySpawn, Payload = payload };
        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(envelope);
        return (EntitySpawnMsg)packet.Body;
    }

    [Test]
    public void Decoder_then_validate_accepts_healthy_player_spawn()
    {
        EntitySpawnMsg decoded = DecodeRoundTrip(ValidPlayer());
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decoded, out string reason), reason);
    }

    [Test]
    public void Overloaded_player_speed_zero_accepts_after_decode()
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.RunSpeed = 0f;
        msg.WalkSpeed = 0f;
        EntitySpawnMsg decoded = DecodeRoundTrip(msg);
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decoded, out string reason), reason);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Invalid_MaxHp_rejects(int maxHp)
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.MaxHp = maxHp;
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=5001 invalid MaxHp"));
        Assert.IsFalse(EntitySpawnWireValidate.TryAccept(DecodeRoundTrip(msg), out _));
    }

    [Test]
    public void Invalid_PAtkSpd_rejects_without_253_fallback()
    {
        EntitySpawnMsg msg = ValidNpc();
        msg.PAtkSpd = 0;
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=6001 invalid PAtkSpd"));
        Assert.IsFalse(EntitySpawnWireValidate.TryAccept(DecodeRoundTrip(msg), out _));
    }

    [Test]
    public void Negative_run_speed_rejects()
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.RunSpeed = -1f;
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=5001 invalid RunSpeed"));
        Assert.IsFalse(EntitySpawnWireValidate.TryAccept(DecodeRoundTrip(msg), out _));
    }

    [Test]
    public void NaN_walk_speed_rejects()
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.WalkSpeed = float.NaN;
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=5001 invalid WalkSpeed"));
        Assert.IsFalse(EntitySpawnWireValidate.TryAccept(DecodeRoundTrip(msg), out _));
    }

    [Test]
    public void Player_race_out_of_range_rejects()
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.Race = 99;
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=5001 invalid Race"));
        Assert.IsFalse(EntitySpawnWireValidate.TryAccept(DecodeRoundTrip(msg), out _));
    }

    [Test]
    public void Race_class_mismatch_logs_but_still_accepted()
    {
        EntitySpawnMsg msg = ValidPlayer();
        msg.Race = (int)CharacterRace.Elf;
        msg.ClassId = (int)ClassId.FIGHTER;
        EntitySpawnMsg decoded = DecodeRoundTrip(msg);
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decoded, out _));
        LogAssert.Expect(LogType.Error, new Regex("Race byte=" + msg.Race + " does not match classId"));
        EntitySpawnWireValidate.LogNonBlockingIssues(decoded);
    }

    [Test]
    public void Stationary_npc_speed_zero_accepted()
    {
        EntitySpawnMsg msg = ValidNpc(run: 0f, walk: 0f);
        EntitySpawnMsg decoded = DecodeRoundTrip(msg);
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decoded, out _));
        LogAssert.Expect(LogType.Error, new Regex("stationary npcId=20001"));
        EntitySpawnWireValidate.LogNonBlockingIssues(decoded);
    }

    [Test]
    public void Live_door_speed_zero_accepted_without_stationary_log()
    {
        EntitySpawnMsg msg = ValidNpc(templateId: 0, run: 0f, walk: 0f);
        msg.Name = "gludin_agit_003_001";
        EntitySpawnMsg decoded = DecodeRoundTrip(msg);
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decoded, out _));
        EntitySpawnWireValidate.LogNonBlockingIssues(decoded);
    }

    [Test]
    public void Speed_transition_normal_to_zero_to_normal_via_decoder()
    {
        EntitySpawnMsg fast = DecodeRoundTrip(ValidPlayer());
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(fast, out _));

        EntitySpawnMsg slow = ValidPlayer();
        slow.RunSpeed = 0f;
        slow.WalkSpeed = 0f;
        EntitySpawnMsg decodedSlow = DecodeRoundTrip(slow);
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(decodedSlow, out _));

        EntitySpawnMsg fastAgain = DecodeRoundTrip(ValidPlayer());
        Assert.IsTrue(EntitySpawnWireValidate.TryAccept(fastAgain, out _));
    }

    [Test]
    public void Zero_speed_playback_rate_has_no_divide_by_zero()
    {
        float rate = LocomotionGait.PlaybackRateForSequence(
            0f,
            0f,
            1f,
            1f,
            LocomotionGait.MinRunRate,
            LocomotionGait.MaxRate);
        Assert.AreEqual(0f, rate, 0.001f);
    }

    [Test]
    public void Invalid_self_EntitySpawn_does_not_set_SessionObjectId()
    {
        System.Type sessionType = typeof(NetSession);
        var go = new GameObject("EntitySpawn-1824-self-reject");
        var session = go.AddComponent<NetSession>();
        try
        {
            MethodInfo apply = sessionType.GetMethod("ApplyEntitySpawn", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(apply);
            EntitySpawnMsg bad = ValidPlayer(objectId: 7001);
            bad.IsSelf = true;
            bad.EntityGeneration = 1;
            bad.MaxHp = 0;
            LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: rejecting objectId=7001 invalid MaxHp"));
            apply.Invoke(session, new object[] { bad });
            Assert.AreEqual(0, session.SessionObjectId);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}