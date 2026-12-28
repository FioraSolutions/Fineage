using UnityEngine;

/// <summary>
/// Viewer-relative hostility for target selection (Next Target / attackable scan).
/// Mirrors Mobius <c>Player.isAutoAttackable</c> where the client has typed fields and relation packets.
/// </summary>
public static class TargetRelation
{
    // Mobius RelationChanged / PledgeProtocol (Fineage-Backend PledgeProtocol.cs).
    public const int RelationPvpFlag = 0x00002;
    public const int RelationHasKarma = 0x00004;
    public const int RelationAllyPledge = 0x00800;
    public const int RelationInSiege = 0x00200;
    public const int RelationSiegeEnemy = 0x01000;
    public const int RelationMutualWar = 0x08000;
    public const int RelationOneSidedWar = 0x10000;

    public static bool IsHostileTarget(Entity self, Entity other)
    {
        if (self == null || other == null || ReferenceEquals(self, other))
            return false;
        if (other.IsDead())
            return false;

        if (IsOwnPetOrSummon(self, other))
            return false;

        if (other is MonsterEntity)
            return true;

        if (other is NpcEntity)
        {
            if (other.Identity == null)
                return false;
            return NetNpcSession.IsAttackable(other.Identity.Id, spawnedAsMonster: false);
        }

        if (other is UserEntity || other is PlayerEntity)
            return IsHostilePlayer(self, other);

        return false;
    }

    static bool IsHostilePlayer(Entity self, Entity other)
    {
        if (ShareParty(self, other))
            return false;

        if (SameClan(self, other))
            return false;

        if (other.ViewerRelationKnown)
            return other.ViewerAutoAttackable;

        if ((other.ViewerRelationBits & RelationAllyPledge) != 0)
            return false;

        if ((other.ViewerRelationBits & (RelationMutualWar | RelationOneSidedWar)) != 0)
            return true;

        if ((other.ViewerRelationBits & RelationSiegeEnemy) != 0 &&
            (other.ViewerRelationBits & RelationInSiege) != 0)
            return true;

        int otherClan = other.Identity != null ? other.Identity.ClanId : 0;
        if (otherClan > 0 && ClanAtWarWith(otherClan))
            return true;

        if (IsPvpFlagged(other) || KarmaOf(other) > 0)
            return true;

        if ((other.ViewerRelationBits & (RelationPvpFlag | RelationHasKarma)) != 0)
            return true;

        return false;
    }

    static bool IsOwnPetOrSummon(Entity self, Entity other)
    {
        if (other.Identity == null || self.Identity == null)
            return false;
        if (other.Identity.Owned)
            return true;
        return other.Identity.SummonOwnerObjectId > 0 &&
               other.Identity.SummonOwnerObjectId == self.Identity.Id;
    }

    static bool ShareParty(Entity self, Entity other)
    {
        int selfId = self.Identity != null ? self.Identity.Id : 0;
        int otherId = other.Identity != null ? other.Identity.Id : 0;
        if (selfId <= 0 || otherId <= 0)
            return false;

        NetPartyMemberList list = PartyPacketServices.LastMemberList;
        NetPartyMemberEntry[] members = list.Members;
        if (members == null || members.Length == 0)
            return false;

        bool hasSelf = false;
        bool hasOther = false;
        for (int i = 0; i < members.Length; i++)
        {
            int id = members[i].ObjectId;
            if (id == selfId)
                hasSelf = true;
            else if (id == otherId)
                hasOther = true;
        }

        return hasSelf && hasOther;
    }

    static bool SameClan(Entity self, Entity other)
    {
        int selfClan = self.Identity != null ? self.Identity.ClanId : 0;
        int otherClan = other.Identity != null ? other.Identity.ClanId : 0;
        return selfClan > 0 && selfClan == otherClan;
    }

    static bool ClanAtWarWith(int otherClanId)
    {
        if (otherClanId <= 0)
            return false;

        NetClanBook book = NetClanBook.Shared;
        if (WarListContains(book.WarsDeclared, otherClanId))
            return true;
        return WarListContains(book.WarsUnderAttack, otherClanId);
    }

    static bool WarListContains(NetPledgeWarEntry[] wars, int clanId)
    {
        if (wars == null)
            return false;
        for (int i = 0; i < wars.Length; i++)
        {
            if (wars[i].ClanId == clanId)
                return true;
        }

        return false;
    }

    static int KarmaOf(Entity entity) =>
        entity.Stats is PlayerStats stats ? stats.Karma : 0;

    static bool IsPvpFlagged(Entity entity)
    {
        if (!(entity.Status is PlayerStatus status))
            return false;
        long flag = status.PvpFlag;
        return flag == NameplateColors.PvpFlagSolid || flag == NameplateColors.PvpFlagBlink;
    }
}