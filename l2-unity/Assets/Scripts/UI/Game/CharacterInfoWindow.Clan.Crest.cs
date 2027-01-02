using UnityEngine;
using UnityEngine.UIElements;

public partial class CharacterInfoWindow
{
    VisualElement _clanCrestIcon;

    void BindClanHeaderCrest(int crestId)
    {
        if (_clanCrestIcon == null)
            return;

        if (crestId <= 0)
        {
            _clanCrestIcon.style.backgroundImage = null;
            return;
        }

        L2InterludeCrestRegistry.EnsureRequested(crestId, 0);
        Texture2D tex = L2InterludeCrestRegistry.GetCachedTexture(L2InterludeCrestKind.Pledge, crestId);
        _clanCrestIcon.style.backgroundImage = tex != null ? new StyleBackground(tex) : null;
    }

    static string FormatLocalClanPrivileges(int mask)
    {
        if (mask == 0)
            return "No clan privileges are assigned to your rank.";

        var lines = new System.Collections.Generic.List<string>();
        if ((mask & ClanPrivileges.CP_CL_JOIN_CLAN) != 0)
            lines.Add("Invite members");
        if ((mask & ClanPrivileges.CP_CL_GIVE_TITLE) != 0)
            lines.Add("Manage titles");
        if ((mask & ClanPrivileges.CP_CL_VIEW_WAREHOUSE) != 0)
            lines.Add("Warehouse search");
        if ((mask & ClanPrivileges.CP_CL_MANAGE_RANKS) != 0)
            lines.Add("Manage ranks");
        if ((mask & ClanPrivileges.CP_CL_PLEDGE_WAR) != 0)
            lines.Add("Clan war");
        if ((mask & ClanPrivileges.CP_CL_DISMISS) != 0)
            lines.Add("Dismiss members");
        if ((mask & ClanPrivileges.CP_CL_REGISTER_CREST) != 0)
            lines.Add("Edit crest");
        if ((mask & ClanPrivileges.CP_CL_MASTER_RIGHTS) != 0)
            lines.Add("Master rights");
        if ((mask & ClanPrivileges.CP_CL_MANAGE_LEVELS) != 0)
            lines.Add("Manage levels");
        if ((mask & ClanPrivileges.CP_CH_OPEN_DOOR) != 0)
            lines.Add("Clan hall: open doors");
        if ((mask & ClanPrivileges.CP_CH_USE_FUNCTIONS) != 0)
            lines.Add("Clan hall: use functions");
        if ((mask & ClanPrivileges.CP_CH_AUCTION) != 0)
            lines.Add("Clan hall: auction");
        if ((mask & ClanPrivileges.CP_CH_DISMISS) != 0)
            lines.Add("Clan hall: dismiss");
        if ((mask & ClanPrivileges.CP_CH_SET_FUNCTIONS) != 0)
            lines.Add("Clan hall: set functions");
        if ((mask & ClanPrivileges.CP_CS_OPEN_DOOR) != 0)
            lines.Add("Castle: open doors");
        if ((mask & ClanPrivileges.CP_CS_MANOR_ADMIN) != 0)
            lines.Add("Castle: manor admin");
        if ((mask & ClanPrivileges.CP_CS_MANAGE_SIEGE) != 0)
            lines.Add("Castle: manage siege");
        if ((mask & ClanPrivileges.CP_CS_USE_FUNCTIONS) != 0)
            lines.Add("Castle: use functions");
        if ((mask & ClanPrivileges.CP_CS_DISMISS) != 0)
            lines.Add("Castle: dismiss");
        if ((mask & ClanPrivileges.CP_CS_TAXES) != 0)
            lines.Add("Castle: taxes");
        if ((mask & ClanPrivileges.CP_CS_MERCENARIES) != 0)
            lines.Add("Castle: mercenaries");
        if ((mask & ClanPrivileges.CP_CS_SET_FUNCTIONS) != 0)
            lines.Add("Castle: set functions");

        return "Your privileges:\n" + string.Join("\n", lines);
    }
}