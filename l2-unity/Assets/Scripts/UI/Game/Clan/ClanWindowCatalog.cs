/// <summary>
/// Interlude sysstring / UI-catalog mappings for <see cref="ClanWindow"/> chrome and detailed clan panels.
/// </summary>
public static class ClanWindowCatalog
{
    public const string UxmlMasterClanResource = "Data/UI/_Elements/Game/Clan/MasterClanWindow";

    public const int SysstringClan = 314;
    public const int SysstringClanInfo = 201;
    public const int SysstringLeader = 342;
    public const int SysstringBase = 343;
    public const int SysstringLevel = 88;
    public const int SysstringAtPeace = 894;
    public const int SysstringMemberInfo = 1322;
    public const int SysstringPrivileges = 1323;
    public const int SysstringWarInfo = 1324;
    public const int SysstringEditPrivileges = 1325;
    public const int SysstringEditCrest = 1326;
    public const int SysstringDeclareWar = 1205;
    public const int SysstringPenalty = 1207;
    public const int SysstringLeave = 337;
    public const int SysstringInvite = 330;
    public const int SysstringJoinClan = 674;
    public const int SysstringAnnouncement = 748;
    public const int SysstringRank = 1328;
    public const int SysstringTitle = 1327;
    public const int SysstringStatus = 346;
    public const int SysstringChangeTitle = 1330;
    public const int SysstringChangeRank = 1331;
    public const int SysstringDismiss = 1334;
    public const int SysstringClanReputation = 1311;
    public const int SysstringIndividualRanking = 1453;
    public const int SysstringCancel = 141;
    public const int SysstringApply = 218;
    public const int SysstringOk = 140;
    public const int SysstringSystemPrivileges = 1377;
    public const int SysstringClanHallPrivileges = 1351;
    public const int SysstringCastlePrivileges = 1357;

    public const string UiKeyNotice = "ui.clan.notice";
    public const string UiKeyJoinShort = "ui.clan.join";
    public const string UiKeyEditAuthShort = "ui.clan.edit_auth";
    public const string UiKeyClanSkills = "ui.clan.clan_skills";
    public const string UiKeyNotRanked = "ui.clan.not_ranked";
    public const string UiKeyEnterName = "ui.clan.enter_name";
    public const string UiKeyRemoveClanTitle = "ui.clan.remove_clan_title";
    public const string UiKeyDelete = "ui.clan.delete";
    public const string UiKeyCastleFortressPrivileges = "ui.clan.castle_fortress_privileges";
    public const string UiKeyRankingPrivilegeTitle = "ui.clan.individual_ranking_privilege";

    /// <summary>Static labels on <c>MasterClanWindow.uxml</c> (dim headers and footer buttons).</summary>
    public static readonly (string ControlName, int SysstringId)[] MasterClanSysstringLabels =
    {
        ("ClanInfoSectionTitle", SysstringClanInfo),
        ("Clan", SysstringClan),
        ("Leader", SysstringLeader),
        ("Base", SysstringBase),
        ("Lv", SysstringLevel),
        ("MemberInfoLabel", SysstringMemberInfo),
        ("PrivilegesLabel", SysstringPrivileges),
        ("ClanInfoLabel", SysstringClanInfo),
        ("PenaltyLabel", SysstringPenalty),
        ("LeaveLabel", SysstringLeave),
        ("WarInfoLabel", SysstringWarInfo),
        ("DeclareWarLabel", SysstringDeclareWar),
        ("InviteLabel", SysstringInvite),
        ("EditCrestLabel", SysstringEditCrest),
    };

    public static readonly (string ControlName, string UiKey)[] MasterClanUiKeys =
    {
        ("NoticeLabel", UiKeyNotice),
        ("ClanEntryLabel", UiKeyJoinShort),
        ("EditAuthLabel", UiKeyEditAuthShort),
    };

    /// <summary>Labels present on multiple detailed-clan UXML templates (by control name).</summary>
    public static readonly (string ControlName, int SysstringId)[] DetailedClanSysstringLabels =
    {
        ("clanRep", SysstringClanReputation),
        ("clanRankName", SysstringRank),
        ("titlePlayer", SysstringTitle),
        ("rankName", SysstringRank),
        ("statusName", SysstringStatus),
        ("TitleLabel", SysstringChangeTitle),
        ("RankLabel", SysstringChangeRank),
        ("DismissLabel", SysstringDismiss),
        ("ButtonLabel", SysstringCancel),
        ("ApplyButtonLabel", SysstringApply),
    };

    public static readonly (string ControlName, string UiKey)[] DetailedClanUiKeys =
    {
        ("titleCenterLabel", UiKeyClanSkills),
        ("clanRankLabel", UiKeyNotRanked),
        ("labelText", UiKeyEnterName),
        ("cancelText", UiKeyRemoveClanTitle),
        ("DelTitleButton", UiKeyDelete),
        ("titleLabel", UiKeyRankingPrivilegeTitle),
        ("EditAuthLabel", UiKeyEditAuthShort),
    };

    public static readonly (string ControlName, int SysstringId)[] DetailedClanOkButtonSysstrings =
    {
        ("OkRankButton", SysstringOk),
        ("OkTitleButton", SysstringOk),
    };

    public static readonly int[] PrivilegePanelHeaderSysstrings =
    {
        SysstringSystemPrivileges,
        SysstringClanHallPrivileges,
        SysstringCastlePrivileges,
    };
}