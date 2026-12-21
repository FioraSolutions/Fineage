/// <summary>
/// Single path for Interlude StatusUpdate HP/MP/CP ids (0x09–0x0c, 0x21–0x22) from zone combat, regen, and equip.
/// </summary>
using System.Collections.Generic;

public static class PlayerVitalStatusApply
{
    public static bool TryApply(Status status, Stats stats, int attributeId, int value)
    {
        if (status == null || stats == null)
            return false;

        switch ((StatusUpdate.AttributeType)attributeId)
        {
            case StatusUpdate.AttributeType.CUR_HP:
                status.SetHp(value);
                return true;
            case StatusUpdate.AttributeType.MAX_HP:
                stats.MaxHp = value;
                return true;
            case StatusUpdate.AttributeType.CUR_MP:
                status.SetMp(value);
                return true;
            case StatusUpdate.AttributeType.MAX_MP:
                stats.MaxMp = value;
                return true;
            case StatusUpdate.AttributeType.CUR_CP:
                if (status is PlayerStatus playerCp)
                    playerCp.Cp = value;
                return true;
            case StatusUpdate.AttributeType.MAX_CP:
                stats.MaxCp = value;
                return true;
            default:
                return false;
        }
    }

    public static bool ApplyAll(Status status, Stats stats, IList<StatusUpdate.Attribute> attributes)
    {
        if (status == null || stats == null || attributes == null || attributes.Count == 0)
            return false;

        bool any = false;
        for (int i = 0; i < attributes.Count; i++)
        {
            if (TryApply(status, stats, attributes[i].id, attributes[i].value))
                any = true;
        }

        Reconcile(status, stats);
        return any;
    }

    public static void Reconcile(Status status, Stats stats)
    {
        if (stats is PlayerStats playerStats && status is PlayerStatus playerStatus)
            PlayerResourceCaps.ReconcilePlayerVitals(playerStats, playerStatus);
    }
}