using System.Collections.Generic;

/// <summary>Retail System Menu row order, labels, and menu icon resource paths.</summary>
public static class SystemMenuCatalog
{
    public readonly struct Entry
    {
        public SystemMenuItemId Id { get; }
        public string RowName { get; }
        public string RowClass { get; }
        public string Label { get; }
        public string IconResourcePath { get; }

        public Entry(
            SystemMenuItemId id,
            string rowName,
            string rowClass,
            string label,
            string iconResourcePath)
        {
            Id = id;
            RowName = rowName;
            RowClass = rowClass;
            Label = label;
            IconResourcePath = iconResourcePath;
        }
    }

    /// <summary>Interlude order: BBS → Macro → Help → Petition → Option → Restart → Quit.</summary>
    public static IReadOnlyList<Entry> Entries { get; } = new[]
    {
        new Entry(
            SystemMenuItemId.Community,
            "CommunityRow",
            "community-btn",
            "Community (Alt+B)",
            "Data/UI/Assets/Menu/icon_community_menu"),
        new Entry(
            SystemMenuItemId.Macro,
            "MacroRow",
            "macro-btn",
            "Macro (Alt+R)",
            "Data/UI/Assets/Menu/icon_additional_menu"),
        new Entry(
            SystemMenuItemId.Help,
            "HelpRow",
            "help-btn",
            "Help",
            "Data/UI/Assets/Menu/icon_exclamatory_menu"),
        new Entry(
            SystemMenuItemId.Petition,
            "PetitionRow",
            "petition-btn",
            "Petition",
            "Data/UI/Assets/Menu/icon_mail_menu"),
        new Entry(
            SystemMenuItemId.Options,
            "OptionsRow",
            "options-btn",
            "Options",
            "Data/UI/Assets/Menu/icon_friend_menu"),
        new Entry(
            SystemMenuItemId.Restart,
            "RestartRow",
            "restart-btn",
            "Restart",
            "Data/UI/Assets/Menu/Icon_df_SystemMenuWnd_ReStart_clear"),
        new Entry(
            SystemMenuItemId.ExitGame,
            "ExitRow",
            "exit-btn",
            "Exit Game",
            "Data/UI/Assets/Menu/icon_power_menu"),
    };
}