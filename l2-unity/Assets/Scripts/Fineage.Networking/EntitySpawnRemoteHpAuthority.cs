using Fineage.Net.Contract;

/// <summary>
/// #2151: EntitySpawn decode fills missing CurHp with MaxHp. For known-remote refresh, only treat HP as
/// authoritative when the packet could not be that default (corpse or damaged CurHp).
/// </summary>
public static class EntitySpawnRemoteHpAuthority
{
    public static bool CurHpAuthoritative(EntitySpawnMsg spawn)
    {
        if (spawn.Dead)
            return true;
        if (spawn.MaxHp <= 0)
            return false;
        return spawn.CurHp != spawn.MaxHp;
    }
}