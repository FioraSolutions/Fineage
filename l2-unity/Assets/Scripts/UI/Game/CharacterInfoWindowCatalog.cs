/// <summary>
/// Layout constants for native <see cref="CharacterInfoWindow"/> (Interlude MainWnd / DetailStatusWnd).
/// </summary>
public static class CharacterInfoWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/CharacterInfoWindow";
    public const string NativeWindowClass = "il-native-character-info-window";

    /// <summary>Interlude sysstring for empty pledge line (<c>DetailStatusWnd</c> default).</summary>
    public const int SysstringNoClan = 431;

    /// <summary>Default noble rank label when no rank data is wired yet.</summary>
    public const int SysstringDefaultRank = 1385;

    /// <summary>
    /// Detail status column / section headers from Interlude <c>sysstring-e</c> (xdat sysstring refs;
    /// same ids as <see cref="PetWindow"/> detail heads where control names match).
    /// </summary>
    public static readonly (string ControlName, int SysstringId)[] DetailStatusSysstringLabels =
    {
        ("Clan", 314),
        ("Lvl", 88),
        ("Status", 346),
        ("CombatName", 93),
        ("StatsName", 103),
        ("SocialName", 100),
        ("txtHeadPhysicalAttack", 94),
        ("txtHeadPhysicalDefense", 95),
        ("txtHeadHitRate", 96),
        ("txtHeadCriticalRate", 113),
        ("txtHeadPhysicalAttackSpeed", 111),
        ("txtHeadMagicalAttack", 98),
        ("txtHeadMagicDefense", 99),
        ("txtHeadPhysicalAvoid", 97),
        ("txtHeadMovingSpeed", 432),
        ("txtHeadMagicCastingSpeed", 112),
        ("HeadSTR", 104),
        ("HeadDEX", 105),
        ("HeadCON", 106),
        ("HeadINT", 107),
        ("HeadWIT", 108),
        ("HeadMEN", 109),
        ("txtHeadCriminalRate", 101),
        ("txtHeadPVP", 102),
    };

    /// <summary>Headers not present as sysstring rows in shipped Interlude tables (xdat literal text).</summary>
    public static readonly (string ControlName, string UiKey)[] DetailStatusUiKeys =
    {
        ("txtHeadSociality", "ui.char_info.sociality_column"),
        ("txtHeadRemainSulffrage", "ui.char_info.recommendations_column"),
    };

    public const float WindowWidthPx = 256f;
    public const float WindowHeightPx = 396f;
    public const float TabRowHeightPx = 41f;
    public const float PanelHeightPx = 335f;
}