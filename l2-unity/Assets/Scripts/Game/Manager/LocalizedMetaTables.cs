using UnityEngine;

/// <summary>Reloads locale-sensitive meta tables when the player switches UI language.</summary>
public static class LocalizedMetaTables
{
    static bool _hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallHook() => EnsureLanguageChangeHook();

    public static void EnsureLanguageChangeHook()
    {
        if (_hooked)
            return;
        _hooked = true;
        FineageLocalization.LanguageChanged += ReloadTextTables;
    }

    static void ReloadTextTables()
    {
        try
        {
            var sys = TablePacketServices.SysStrings;
            if (sys != null)
                sys.Initialize();

            var sysMsg = TablePacketServices.SystemMessages;
            if (sysMsg != null)
                sysMsg.Initialize();

            var itemNames = TablePacketServices.ItemNames;
            if (itemNames != null)
                itemNames.Initialize();

            var skillNames = TablePacketServices.SkillNames;
            if (skillNames != null)
                skillNames.Initialize();

            var npcNames = TablePacketServices.NpcNames;
            if (npcNames != null)
                npcNames.ReloadForLocaleChange();

            var questNames = TablePacketServices.QuestNames;
            if (questNames != null)
                questNames.ReloadForLocaleChange();

            var actionNames = TablePacketServices.ActionNames;
            if (actionNames != null)
                actionNames.Initialize();

            InterludeZoneNameTable.ReloadForLocaleChange();
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
        }
    }
}