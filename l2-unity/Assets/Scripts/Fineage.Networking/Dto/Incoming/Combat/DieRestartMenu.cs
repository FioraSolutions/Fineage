using Fineage.Net.Contract;

/// <summary>Mobius <c>RestartMenuWnd</c> visibility and revive actions per <see cref="EntityDieMsg.RestartFlags"/>.</summary>
public static class DieRestartMenu
{
    /// <summary>
    /// Mobius <c>Die</c> village button (not yet on backend <see cref="EntityDieMsg"/> tail; zone fanout omits it today).
    /// </summary>
    public const int RestartVillage = 8;

    /// <summary>
    /// Mobius fixed-respawn button (not yet on backend <see cref="EntityDieMsg"/> tail).
    /// </summary>
    public const int RestartFixed = 16;

    /// <summary>
    /// Mobius <c>RequestRestartPoint</c> case 4 — pending <c>DeathProtocol.ReviveToFixed</c> on Fineage-Backend.
    /// </summary>
    public const int ReviveToFixedAction = 6;

    /// <summary>
    /// Player die tail on the wire may omit <see cref="RestartVillage"/> while still allowing village
    /// restart; set it for menu display only. Server validation is unchanged.
    /// </summary>
    public static int NormalizeRestartFlags(int wireFlags)
    {
        if ((wireFlags & RestartVillage) != 0)
            return wireFlags;
        return wireFlags | RestartVillage;
    }

    public static bool ShowsVillage(int flags) => (flags & RestartVillage) != 0;

    public static bool ShowsClanHall(int flags) => (flags & EntityDieMsg.RestartClanHall) != 0;

    public static bool ShowsCastle(int flags) => (flags & EntityDieMsg.RestartCastle) != 0;

    public static bool ShowsSiegeHq(int flags) => (flags & EntityDieMsg.RestartSiegeHq) != 0;

    public static bool ShowsFixed(int flags) => (flags & RestartFixed) != 0;
}