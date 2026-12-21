/// <summary>
/// Applies karma and PvP flag onto a live <see cref="Entity"/> from UserInfo, RelationChanged, or CharInfo spawn.
/// </summary>
public static class PlayerSocialStatusApply
{
    public static void Apply(Entity entity, int karma, long pvpFlag)
    {
        if (entity == null)
            return;
        if (entity.Stats is PlayerStats stats)
            stats.Karma = karma;
        if (entity.Status is PlayerStatus status)
            status.PvpFlag = pvpFlag;
    }
}