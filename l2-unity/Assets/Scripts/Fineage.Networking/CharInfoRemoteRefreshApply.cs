using System;

/// <summary>
/// Repeated CharInfo / EntitySpawn refresh for a remote user already in the world (#2151).
/// Wire CharInfo omits current HP; EntitySpawn may omit CurHp on the tail — mappers stub full HP for first sight.
/// Updates must not overwrite combat resources the client already holds from StatusUpdate / combat.
/// </summary>
public static class CharInfoRemoteRefreshApply
{
    public static void MergeForExistingRemote(
        CharInfoDto incoming,
        Status existingStatus,
        PlayerStats existingStats,
        bool existingDead)
    {
        if (incoming == null || existingStatus == null)
            return;

        if (incoming.AlikeDead)
        {
            incoming.Status.SetHp(0);
            return;
        }

        if (existingDead)
            return;

        if (incoming.CurHpAuthoritative)
        {
            ClampIncomingToNewMax(incoming);
            return;
        }

        int maxHp = incoming.Stats.MaxHp > 0 ? incoming.Stats.MaxHp : existingStats.MaxHp;
        if (maxHp <= 0)
            maxHp = 100;

        incoming.Stats.MaxHp = maxHp;
        double preservedHp = Math.Min(existingStatus.GetHp(), maxHp);
        incoming.Status.SetHp(preservedHp);
        incoming.Status.SetMp(existingStatus.GetMp());

        PlayerStatus incomingPlayer = incoming.Status as PlayerStatus;
        PlayerStatus existingPlayer = existingStatus as PlayerStatus;
        if (incomingPlayer != null && existingPlayer != null)
            incomingPlayer.Cp = existingPlayer.Cp;
    }

    static void ClampIncomingToNewMax(CharInfoDto incoming)
    {
        int maxHp = incoming.Stats.MaxHp;
        if (maxHp <= 0)
            return;
        double hp = incoming.Status.GetHp();
        if (hp > maxHp)
            incoming.Status.SetHp(maxHp);
    }
}