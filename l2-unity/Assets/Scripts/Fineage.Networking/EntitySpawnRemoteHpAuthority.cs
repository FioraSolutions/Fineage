using Fineage.Net.Contract;

/// <summary>
/// #2151 / #2758 CL-7: EntitySpawn decode fills missing CurHp with MaxHp. For known-remote refresh, trust
/// enter-view HP when the optional CurHp tail was on the wire (<see cref="EntitySpawnMsg.CurHpPresent"/>)
/// or the spawn marks a corpse.
/// </summary>
public static class EntitySpawnRemoteHpAuthority
{
    public static bool CurHpAuthoritative(EntitySpawnMsg spawn)
    {
        if (spawn == null)
            return false;
        if (spawn.Dead)
            return true;
        return spawn.CurHpPresent;
    }
}