using Fineage.Net.Contract;

/// <summary>Mobius <c>RestartMenuWnd</c> visibility and <see cref="ReviveRequestNetMsg"/> actions per <see cref="EntityDieMsg.RestartFlags"/>.</summary>
public static class DieRestartMenu
{
    /// <summary>
    /// Player die tail on the wire may omit <see cref="EntityDieMsg.RestartVillage"/> while still allowing village
    /// restart; set it for menu display only. Server validation is unchanged.
    /// </summary>
    public static int NormalizeRestartFlags(int wireFlags)
    {
        if ((wireFlags & EntityDieMsg.RestartVillage) != 0)
            return wireFlags;
        return wireFlags | EntityDieMsg.RestartVillage;
    }

    public static bool ShowsVillage(int flags) => (flags & EntityDieMsg.RestartVillage) != 0;

    public static bool ShowsClanHall(int flags) => (flags & EntityDieMsg.RestartClanHall) != 0;

    public static bool ShowsCastle(int flags) => (flags & EntityDieMsg.RestartCastle) != 0;

    public static bool ShowsSiegeHq(int flags) => (flags & EntityDieMsg.RestartSiegeHq) != 0;

    public static bool ShowsFixed(int flags) => (flags & EntityDieMsg.RestartFixed) != 0;
}