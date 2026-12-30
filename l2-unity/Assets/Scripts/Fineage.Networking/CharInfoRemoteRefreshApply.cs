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
        Stats existingStats,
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
            if (ShouldPreserveHpOverStaleAuthoritativeSpawn(incoming, existingStatus))
            {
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
                return;
            }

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

    /// <summary>
    /// A deferred or replayed EntitySpawn can carry an authoritative CurHp that is newer than first sight
    /// but older than a StatusUpdate already applied on the entity. Do not heal away combat damage unless
    /// the packet is a full-heal re-entry snapshot (CurHp == MaxHp).
    /// </summary>
    internal static bool ShouldPreserveHpOverStaleAuthoritativeSpawn(CharInfoDto incoming, Status existingStatus)
    {
        if (incoming == null || existingStatus == null)
            return false;

        int maxHp = incoming.Stats.MaxHp;
        if (maxHp <= 0)
            return false;

        double existingHp = existingStatus.GetHp();
        double incomingHp = incoming.Status.GetHp();
        const double epsilon = 0.001;
        if (incomingHp <= existingHp + epsilon)
            return false;
        if (Math.Abs(incomingHp - maxHp) <= epsilon)
            return false;
        return incomingHp < maxHp;
    }
}