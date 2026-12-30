using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>BE-8 / CL-6: <see cref="NetOpcode.AttackState"/> legacy positive-count tail vs extended negative-count per-target rows.</summary>
public sealed class AttackStateWireContractTests
{
    static AttackStateMsg Swing() => new()
    {
        AttackerValue = 7,
        AttackerGeneration = 1,
        TargetValue = 9,
        TargetGeneration = 1,
        Damage = 120,
        Flags = 0x20,
        AttackerX = 1,
        AttackerY = 2,
        AttackerZ = 3,
        TargetX = 4,
        TargetY = 5,
        TargetZ = 6
    };

    [Fact]
    public void Legacy_single_hit_tail_is_absent_and_matches_pre_be8_byte_length()
    {
        byte[] bytes = NetCodec.EncodeAttackState(Swing());
        Assert.Equal(53, bytes.Length);
        Assert.Empty(NetCodec.DecodeAttackState(bytes).ExtraHits);
    }

    [Fact]
    public void Legacy_dual_second_hit_tail_is_byte_identical_to_pre_be8_shape()
    {
        var swing = Swing();
        swing.ExtraHits = new[] { new AttackHitNet { Damage = 0, Flags = 0x80 } };
        byte[] bytes = NetCodec.EncodeAttackState(swing);

        Assert.Equal(53 + 4 + 4 + 1, bytes.Length);
        Assert.Equal(new byte[] { 1, 0, 0, 0 }, bytes[53..57]);

        var back = NetCodec.DecodeAttackState(bytes);
        var second = Assert.Single(back.ExtraHits);
        Assert.Equal(0, second.TargetObjectId);
        Assert.Equal(0, second.Damage);
        Assert.Equal(0x80, second.Flags);
        Assert.Equal(120, back.Damage);
    }

    [Fact]
    public void Extended_negative_count_round_trips_three_splash_rows_with_flags()
    {
        var swing = Swing();
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = 101, Damage = 55, Flags = 0x20 },
            new AttackHitNet { TargetObjectId = 102, Damage = 0, Flags = 0x80 },
            new AttackHitNet { TargetObjectId = 103, Damage = 12, Flags = 0x10 }
        };
        byte[] bytes = NetCodec.EncodeAttackState(swing);
        Assert.Equal(53 + 4 + 3 * (4 + 4 + 1), bytes.Length);
        Assert.Equal(new byte[] { 0xFD, 0xFF, 0xFF, 0xFF }, bytes[53..57]);

        var back = NetCodec.DecodeAttackState(bytes);
        Assert.Equal(3, back.ExtraHits.Length);
        Assert.Equal((101, 55, (byte)0x20), (back.ExtraHits[0].TargetObjectId, back.ExtraHits[0].Damage, back.ExtraHits[0].Flags));
        Assert.Equal((102, 0, (byte)0x80), (back.ExtraHits[1].TargetObjectId, back.ExtraHits[1].Damage, back.ExtraHits[1].Flags));
        Assert.Equal((103, 12, (byte)0x10), (back.ExtraHits[2].TargetObjectId, back.ExtraHits[2].Damage, back.ExtraHits[2].Flags));
    }

    [Fact]
    public void Protocol_cap_covers_mobius_polearm_splash()
    {
        Assert.True(AttackWire.MaxExtendedExtraHitCount >= AttackWire.MaxPoleSplashHits);
        Assert.Equal(7, AttackWire.MaxPoleSplashHits);
        Assert.Equal(8, AttackWire.MaxAtkCountMax);
    }

    [Fact]
    public void Extended_encode_clamps_max_plus_one_without_throwing()
    {
        var swing = Swing();
        swing.ExtraHits = BuildExtendedHits(AttackWire.MaxExtendedExtraHitCount + 1);
        byte[] bytes = NetCodec.EncodeAttackState(swing);
        var back = NetCodec.DecodeAttackState(bytes);
        Assert.Equal(AttackWire.MaxExtendedExtraHitCount, back.ExtraHits.Length);
        Assert.Equal(AttackWire.MaxExtendedExtraHitCount, back.ExtraHits[^1].TargetObjectId);
    }

    [Fact]
    public void Decode_rejects_out_of_range_counts_without_overflow()
    {
        byte[] frame = NetCodec.EncodeAttackState(Swing());
        Assert.Throws<InvalidDataException>(() => DecodeWithWireCount(frame, AttackWire.MaxLegacyPositiveExtraHitCount + 1));
        Assert.Throws<InvalidDataException>(() => DecodeWithWireCount(frame, int.MinValue));
        Assert.Throws<InvalidDataException>(() => DecodeWithWireCount(frame, -(AttackWire.MaxExtendedExtraHitCount + 1)));
    }

    [Fact]
    public void Splash_hit_list_builder_maps_extended_target_ids()
    {
        var swing = Swing();
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = 201, Damage = 3, Flags = 0 },
            new AttackHitNet { TargetObjectId = 202, Damage = 4, Flags = 0x20 }
        };
        Hit[] rows = AttackHitListBuild.FromAttackState(swing);
        Assert.Equal(3, rows.Length);
        Assert.Equal(9, rows[0].TargetId);
        Assert.Equal(201, rows[1].TargetId);
        Assert.Equal(202, rows[2].TargetId);
        AttackHitShotPlan plan = AttackHitShotPlan.FromHits(rows);
        Assert.Equal(1, plan.ShotCount);
        Assert.Equal(0.5f, plan.CycleFractionForRow(0), 3);
        Assert.Equal(0.5f, plan.CycleFractionForRow(2), 3);
    }

    static AttackHitNet[] BuildExtendedHits(int count) =>
        Enumerable.Range(1, count).Select(id => new AttackHitNet { TargetObjectId = id, Damage = id * 2, Flags = 0x20 }).ToArray();

    static AttackStateMsg DecodeWithWireCount(byte[] singleHitFrame, int wireCount)
    {
        byte[] frame = (byte[])singleHitFrame.Clone();
        int rowBytes = wireCount switch
        {
            > 0 => wireCount * 5,
            < 0 when wireCount != int.MinValue => -wireCount * 9,
            _ => 0
        };
        Array.Resize(ref frame, 53 + 4 + rowBytes);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(53, 4), wireCount);
        return NetCodec.DecodeAttackState(frame);
    }
}