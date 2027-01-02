using System;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Interlude C6 recommendations: evaluate wire, zone propagation, nameplate tint (#1802).</summary>
public sealed class InterludeC6RecommendationsEditModeTests
{
    static readonly Color DefaultWhite = Color.white;

    [Test]
    public void RequestEvaluate_mobius_opcode_and_target_body()
    {
        const int targetObjectId = 0x01_00_02_03;
        Assert.AreEqual(0xB9, (int)GameClientPacketType.RequestEvaluate);

        var dto = new RequestEvaluateDto { TargetObjectId = targetObjectId };
        var writer = new PacketWriter();
        dto.WriteTo(writer);
        byte[] wire = writer.BuildGame((byte)GameClientPacketType.RequestEvaluate);
        Assert.GreaterOrEqual(wire.Length, 5);
        Assert.AreEqual(0xB9, wire[0]);
        int decodedTarget = ReadBigEndianInt32(wire, 1);
        Assert.AreEqual(targetObjectId, decodedTarget);
    }

    [Test]
    public void EvaluateRequest_zone_codec_round_trips_at_0x0401()
    {
        const int target = 9001;
        var msg = new EvaluateRequestNetMsg { TargetObjectId = target };
        byte[] wire = NetCodec.EncodeEvaluateRequest(msg);
        EvaluateRequestNetMsg decoded = NetCodec.DecodeEvaluateRequest(wire);
        Assert.AreEqual(target, decoded.TargetObjectId);
        Assert.AreEqual(NetOpcode.RequestEvaluate, 0x0401);
        Assert.AreEqual(NetOpcode.DoorGateAnswer, 0x0400);
    }

    [Test]
    public void UserInfo_zone_codec_recommendation_tail()
    {
        var msg = MinimalUserInfo();
        msg.RecomLeft = 12;
        msg.RecomHave = 200;
        UserInfoNetMsg round = NetCodec.DecodeUserInfo(NetCodec.EncodeUserInfo(msg));
        Assert.IsTrue(round.RecommendationsPresent);
        Assert.AreEqual(12, round.RecomLeft);
        Assert.AreEqual(200, round.RecomHave);
    }

    [Test]
    public void EntitySpawn_zone_codec_recom_bytes_before_hand_speed_tail()
    {
        var spawn = MinimalEntitySpawn();
        spawn.RecomLeft = 5;
        spawn.RecomHave = 128;
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(NetCodec.EncodeEntitySpawn(spawn));
        Assert.AreEqual(5, decoded.RecomLeft);
        Assert.AreEqual(128, decoded.RecomHave);
        Assert.AreEqual(11, decoded.Rhand);
        Assert.AreEqual(22, decoded.Lhand);
        Assert.AreEqual(333, decoded.MAtkSpd);
    }

    [Test]
    public void EntitySpawn_legacy_frame_without_recom_bytes_decodes_hands_unchanged()
    {
        var spawn = MinimalEntitySpawn();
        spawn.RecomLeft = 9;
        spawn.RecomHave = 77;
        byte[] full = NetCodec.EncodeEntitySpawn(spawn);
        byte[] legacy = StripEntitySpawnRecomTail(full);
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(legacy);
        Assert.AreEqual(0, decoded.RecomLeft);
        Assert.AreEqual(0, decoded.RecomHave);
        Assert.AreEqual(11, decoded.Rhand);
        Assert.AreEqual(22, decoded.Lhand);
        Assert.AreEqual(333, decoded.MAtkSpd);
    }

    [Test]
    public void PlayerStats_clamps_recommendation_counters()
    {
        var stats = new PlayerStats();
        stats.RecomHave = 400;
        stats.RecomLeft = -5;
        Assert.AreEqual(255, stats.RecomHave);
        Assert.AreEqual(0, stats.RecomLeft);
    }

    [Test]
    public void Nameplate_recommendation_blue_curve()
    {
        Assert.IsFalse(NameplateColors.TryResolveRecommendationRgb(0, out _, out _, out _));

        Assert.IsTrue(NameplateColors.TryResolveRecommendationRgb(255, out byte rMax, out byte gMax, out byte bMax));
        Assert.AreEqual(0, rMax);
        Assert.AreEqual(0, gMax);
        Assert.AreEqual(255, bMax);

        Assert.IsTrue(NameplateColors.TryResolveRecommendationRgb(128, out byte rMid, out byte gMid, out byte bMid));
        Assert.AreEqual(127, rMid);
        Assert.AreEqual(127, gMid);
        Assert.AreEqual(255, bMid);

        Color c0 = NameplateColors.Resolve(DefaultWhite, karma: 0, pvpFlag: 0, 0, recomHave: 0);
        Assert.AreEqual(DefaultWhite, c0);

        Color c255 = NameplateColors.Resolve(DefaultWhite, karma: 0, pvpFlag: 0, 0, recomHave: 255);
        Assert.AreEqual(new Color32(0, 0, 255, 255), c255);
    }

    [Test]
    public void Nameplate_karma_and_pvp_override_recommendation_blue()
    {
        Color karma = NameplateColors.Resolve(DefaultWhite, karma: 120, pvpFlag: 0, 0, recomHave: 255);
        Assert.IsTrue(NameplateColors.TryResolveKarmaRgb(120, out byte kr, out byte kg, out byte kb));
        Assert.AreEqual(new Color32(kr, kg, kb, 255), karma);

        Color pvpSolid = NameplateColors.Resolve(DefaultWhite, karma: 0, pvpFlag: NameplateColors.PvpFlagSolid, 0, recomHave: 255);
        Assert.AreEqual(NameplateColors.PurpleFlag, pvpSolid);

        Color pvpBlinkPurple = NameplateColors.Resolve(
            DefaultWhite, karma: 0, pvpFlag: NameplateColors.PvpFlagBlink, 0.0, recomHave: 255);
        Assert.AreEqual(NameplateColors.PurpleFlag, pvpBlinkPurple);
    }

    [Test]
    public void Interlude_catalog_action_40_uses_recommend_wire_kind()
    {
        InterludeActionCatalog.EnsureLoaded();
        Assert.IsTrue(InterludeActionCatalog.TryGet(40, out InterludeActionCatalog.Entry entry));
        Assert.AreEqual(InterludeActionWireKind.RecommendTarget, entry.WireKind);
        Assert.AreEqual((int)ActionType.Recommend, 40);
    }

    [Test]
    public void Chat_evaluate_route_is_not_user_command()
    {
        Assert.IsTrue(PlayerCommands.TryParse("/evaluate", out PlayerCommandData cmd, out string arg));
        ChatPlayerCommandRoute route = ChatPlayerCommandRoutes.Resolve(cmd, arg);
        Assert.AreEqual(ChatPlayerCommandRouteKind.Evaluate, route.Kind);
    }

    static EntitySpawnMsg MinimalEntitySpawn()
    {
        return new EntitySpawnMsg
        {
            EntityValue = 99,
            EntityGeneration = 1,
            Kind = EntityKindNet.Player,
            TemplateId = 1,
            MaxHp = 100,
            PAtkSpd = 300,
            Team = 0,
            Rhand = 11,
            Lhand = 22,
            MAtkSpd = 333,
        };
    }

    /// <summary>Remove the two recom bytes between Team and the 12-byte rhand/lhand/mAtkSpd tail.</summary>
    static byte[] StripEntitySpawnRecomTail(byte[] full)
    {
        const int handSpeedTailBytes = 12;
        int recomStart = full.Length - handSpeedTailBytes - 2;
        byte[] legacy = new byte[full.Length - 2];
        Buffer.BlockCopy(full, 0, legacy, 0, recomStart);
        Buffer.BlockCopy(full, recomStart + 2, legacy, recomStart, handSpeedTailBytes);
        return legacy;
    }

    static UserInfoNetMsg MinimalUserInfo()
    {
        return new UserInfoNetMsg
        {
            EntityValue = 1,
            EntityGeneration = 1,
            Name = "Hero",
            ClassId = 0,
            MaxHp = 100,
            CurHp = 100,
            Paperdoll = Array.Empty<PaperdollSlotNet>(),
        };
    }

    static int ReadBigEndianInt32(byte[] data, int offset)
    {
        return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
    }
}