using System.Collections.Generic;

/// <summary>
/// Interlude SystemMenuWnd catalog (docs/ui-original/SystemMenuWnd.json + SystemMenuWnd.uc).
/// </summary>
public static class SystemMenuCatalog
{
    public const string WindowTitleKey = "ui.sysmenu.title";
    public const float WindowWidthPx = 172f;
    public const float WindowHeightPx = 295f;
    public const float BodyHeightPx = 275f;
    public const string BackTexturePath = "Data/UI/Menu/Interlude/SystemMenu_Interlude_Back";
    public const string MinimizedIconPath = "Data/UI/Menu/Interlude/Menu_Interlude_MenuIcon4";
    public const string MinimizedTooltipKey = "ui.sysmenu.minimized_tooltip";

    public readonly struct Entry
    {
        public SystemMenuItemId Id { get; }
        public string RowName { get; }
        public string RowClass { get; }
        public string LabelKey { get; }
        public string NormalIconPath { get; }
        public string OverIconPath { get; }
        public string DownIconPath { get; }
        public string IconResourcePath => NormalIconPath;

        public Entry(
            SystemMenuItemId id,
            string rowName,
            string rowClass,
            string labelKey,
            string normalIconPath,
            string overIconPath,
            string downIconPath)
        {
            Id = id;
            RowName = rowName;
            RowClass = rowClass;
            LabelKey = labelKey;
            NormalIconPath = normalIconPath;
            OverIconPath = overIconPath;
            DownIconPath = downIconPath;
        }
    }

    /// <summary>Interlude order: BBS → Macro → Help → Petition → Option → Restart → Quit.</summary>
    public static IReadOnlyList<Entry> Entries { get; } = new[]
    {
        new Entry(
            SystemMenuItemId.Community,
            "CommunityRow",
            "community-btn",
            "ui.sysmenu.community",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1_Down"),
        new Entry(
            SystemMenuItemId.Macro,
            "MacroRow",
            "macro-btn",
            "ui.sysmenu.macro",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2_Down"),
        new Entry(
            SystemMenuItemId.Help,
            "HelpRow",
            "help-btn",
            "ui.sysmenu.help",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3_Down"),
        new Entry(
            SystemMenuItemId.Petition,
            "PetitionRow",
            "petition-btn",
            "ui.sysmenu.petition",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4_Down"),
        new Entry(
            SystemMenuItemId.Options,
            "OptionsRow",
            "options-btn",
            "ui.sysmenu.options",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5_Down"),
        new Entry(
            SystemMenuItemId.Restart,
            "RestartRow",
            "restart-btn",
            "ui.sysmenu.restart",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6_Down"),
        new Entry(
            SystemMenuItemId.ExitGame,
            "ExitRow",
            "exit-btn",
            "ui.sysmenu.exit",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7_Down"),
    };
}
