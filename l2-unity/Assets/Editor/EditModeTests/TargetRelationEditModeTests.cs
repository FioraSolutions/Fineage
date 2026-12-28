using NUnit.Framework;
using UnityEngine;

public sealed class TargetRelationEditModeTests
{
    [Test]
    public void Peaceful_player_is_not_hostile_without_pvp_karma_or_war()
    {
        var self = MakePlayer(1, clanId: 10);
        var other = MakePlayer(2, clanId: 20);
        Assert.IsFalse(TargetRelation.IsHostileTarget(self, other));
    }

    [Test]
    public void Pk_player_is_hostile()
    {
        var self = MakePlayer(1);
        var pk = MakePlayer(2);
        pk.Stats = new PlayerStats { Karma = 500 };
        Assert.IsTrue(TargetRelation.IsHostileTarget(self, pk));
    }

    [Test]
    public void Party_member_never_hostile_even_when_flagged()
    {
        var self = MakePlayer(100);
        var mate = MakePlayer(101);
        mate.Status = new PlayerStatus { PvpFlag = NameplateColors.PvpFlagSolid };
        PartyPacketServices.ApplyMemberList(new NetPartyMemberList
        {
            Members = new[]
            {
                new NetPartyMemberEntry { ObjectId = 100 },
                new NetPartyMemberEntry { ObjectId = 101 },
            },
        });
        Assert.IsFalse(TargetRelation.IsHostileTarget(self, mate));
    }

    [Test]
    public void Server_auto_attackable_flag_is_used_when_relation_known()
    {
        var self = MakePlayer(1);
        var other = MakePlayer(2);
        other.ApplyViewerRelation(0, autoAttackable: true);
        Assert.IsTrue(TargetRelation.IsHostileTarget(self, other));
    }

    static PlayerEntity MakePlayer(int id, int clanId = 0)
    {
        var go = new GameObject("player-" + id);
        var entity = go.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = id, ClanId = clanId };
        var status = new PlayerStatus();
        status.SetHp(100);
        entity.Status = status;
        entity.Stats = new PlayerStats();
        return entity;
    }

    [TearDown]
    public void TearDown()
    {
        PartyPacketServices.ApplyMemberList(new NetPartyMemberList
        {
            Members = System.Array.Empty<NetPartyMemberEntry>(),
        });
        var players = Object.FindObjectsByType<PlayerEntity>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null)
                Object.DestroyImmediate(players[i].gameObject);
        }
    }
}