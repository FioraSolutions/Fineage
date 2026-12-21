/// <summary>
/// EntitySpawn attack/cast speed fields (#2260 / backend #1287). Keeps NetSession apply thin and testable.
/// </summary>
public static class EntitySpawnCombatStatsApply
{
    public static void ApplyMandatoryPAtkSpd(Stats stats, int entityObjectId, int pAtkSpd)
    {
        if (stats == null)
            return;

        if (pAtkSpd <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                "EntitySpawn: missing PAtkSpd for objectId=" + entityObjectId + " (packet=" + pAtkSpd + ")");
            return;
        }

        stats.PAtkSpd = pAtkSpd;
        stats.BasePAtkSpeed = pAtkSpd;
        stats.PAtkRealSpeed = pAtkSpd;
    }

    /// <summary>Mobius mandatory tail after Lhand; must not be skipped when &gt; 0.</summary>
    public static void ApplyMandatoryMAtkSpd(Stats stats, int entityObjectId, int mAtkSpd)
    {
        if (stats == null)
            return;

        if (mAtkSpd <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                "EntitySpawn: missing MAtkSpd for objectId=" + entityObjectId + " (packet=" + mAtkSpd + ")");
            return;
        }

        stats.MAtkSpd = mAtkSpd;
    }
}