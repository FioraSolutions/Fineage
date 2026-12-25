using System.Collections.Generic;

/// <summary>
/// Interlude SystemMenuWnd catalog (docs/ui-original/SystemMenuWnd.json + SystemMenuWnd.uc).
/// </summary>
public static class SystemMenuCatalog
{
    public const string WindowTitle = "System Menu";
    public const float WindowWidthPx = 172f;
    public const float WindowHeightPx = 295f;
    public const float BodyHeightPx = 275f;
    public const string BackTexturePath = "Data/UI/Menu/Interlude/SystemMenu_Interlude_Back";
    public const string MinimizedIconPath = "Data/UI/Menu/Interlude/Menu_Interlude_MenuIcon4";
    public const string MinimizedTooltip = "System (Alt+X)";

    public readonly struct Entry
    {
        public SystemMenuItemId Id { get; }
        public string RowName { get; }
        public string RowClass { get; }
        public string Label { get; }
        public string NormalIconPath { get; }
        public string OverIconPath { get; }
        public string DownIconPath { get; }
        public string IconResourcePath => NormalIconPath;

        public Entry(
            SystemMenuItemId id,
            string rowName,
            string rowClass,
            string label,
            string normalIconPath,
            string overIconPath,
            string downIconPath)
        {
            Id = id;
            RowName = rowName;
            RowClass = rowClass;
            Label = label;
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
            "Community(Alt+B)",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon1_Down"),
        new Entry(
            SystemMenuItemId.Macro,
            "MacroRow",
            "macro-btn",
            "Macro(Alt+R)",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon2_Down"),
        new Entry(
            SystemMenuItemId.Help,
            "HelpRow",
            "help-btn",
            "Help",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon3_Down"),
        new Entry(
            SystemMenuItemId.Petition,
            "PetitionRow",
            "petition-btn",
            "Petition",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon4_Down"),
        new Entry(
            SystemMenuItemId.Options,
            "OptionsRow",
            "options-btn",
            "Options",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon5_Down"),
        new Entry(
            SystemMenuItemId.Restart,
            "RestartRow",
            "restart-btn",
            "Restart",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon6_Down"),
        new Entry(
            SystemMenuItemId.ExitGame,
            "ExitRow",
            "exit-btn",
            "Exit Game",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7_Over",
            "Data/UI/Menu/Interlude/SystemMenu_Interlude_Icon7_Down"),
    };
}
