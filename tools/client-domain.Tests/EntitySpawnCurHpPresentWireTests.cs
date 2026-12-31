using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>#2758 CL-7: optional EntitySpawn CurHp tail vs decode metadata <see cref="EntitySpawnMsg.CurHpPresent"/>.</summary>
public sealed class EntitySpawnCurHpPresentWireTests
{
    static EntitySpawnMsg MinimalSpawn(int maxHp, int curHp, bool dead = false)
    {
        return new EntitySpawnMsg
        {
            EntityValue = 42,
            EntityGeneration = 1,
            Kind = EntityKindNet.Player,
            Name = "Peer",
            ClassId = 25,
            Race = 1,
            Sex = 0,
            X = 1,
            Y = 2,
            Z = 3,
            Heading = 4,
            RunSpeed = 100f,
            WalkSpeed = 60f,
            Running = true,
            Attackable = false,
            Paperdoll = System.Array.Empty<int>(),
            Dead = dead,
            Level = 10,
            MaxHp = maxHp,
            CurHp = curHp,
            PAtkSpd = 300,
            Karma = 0,
            PvpFlag = 0,
            Title = "",
            MAtkSpd = 333,
        };
    }

    [Fact]
    public void Round_trip_sets_CurHpPresent_when_tail_on_wire()
    {
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(
            NetCodec.EncodeEntitySpawn(MinimalSpawn(maxHp: 500, curHp: 321)));

        Assert.True(decoded.CurHpPresent);
        Assert.Equal(321, decoded.CurHp);
        Assert.True(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(decoded));
    }

    [Fact]
    public void Round_trip_explicit_full_hp_is_authoritative()
    {
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(
            NetCodec.EncodeEntitySpawn(MinimalSpawn(maxHp: 500, curHp: 500)));

        Assert.True(decoded.CurHpPresent);
        Assert.Equal(500, decoded.CurHp);
        Assert.True(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(decoded));
    }

    [Fact]
    public void Round_trip_corpse_is_authoritative_without_requiring_present_flag()
    {
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(
            NetCodec.EncodeEntitySpawn(MinimalSpawn(maxHp: 500, curHp: 0, dead: true)));

        Assert.True(decoded.Dead);
        Assert.Equal(0, decoded.CurHp);
        Assert.True(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(decoded));
    }

    [Fact]
    public void Absent_CurHp_tail_fills_full_hp_but_not_present()
    {
        EntitySpawnMsg decoded = new EntitySpawnMsg
        {
            Dead = false,
            MaxHp = 500,
            CurHp = 500,
            CurHpPresent = false,
        };

        Assert.False(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(decoded));
    }

    [Fact]
    public void WireMetadata_copy_survives_manual_duplicate()
    {
        EntitySpawnMsg source = NetCodec.DecodeEntitySpawn(
            NetCodec.EncodeEntitySpawn(MinimalSpawn(maxHp: 400, curHp: 250)));
        var copy = new EntitySpawnMsg { MaxHp = source.MaxHp, CurHp = source.CurHp };
        EntitySpawnMsgWireMetadata.CopyFrom(source, copy);
        Assert.True(copy.CurHpPresent);
        Assert.True(EntitySpawnRemoteHpAuthority.CurHpAuthoritative(copy));
    }
}