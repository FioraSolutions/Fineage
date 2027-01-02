/// <summary>
/// Interlude sysstring ids for MacroListWnd / FriendWnd chrome. Windows are not ported yet; catalog supports live locale resolution.
/// </summary>
public static class MacroFriendWindowCatalog
{
    public const int SysstringMacroList = 655;
    public const int SysstringMacroEdit = 656;
    public const int SysstringMacroMenu = 711;
    public const int SysstringFriends = 904;
    public const int SysstringBlock = 993;
    public const int SysstringChatWithFriends = 997;

    public static string ResolveMacroListTitle()
    {
        return TryGetSysstring(SysstringMacroList, out string text) ? text : string.Empty;
    }

    public static string ResolveFriendsWindowTitle()
    {
        return TryGetSysstring(SysstringFriends, out string text) ? text : string.Empty;
    }

    public static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            UnityEngine.Debug.LogError(
                "[MacroFriendWindow] TablePacketServices.SysStrings is not loaded for id=" + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            UnityEngine.Debug.LogError("[MacroFriendWindow] missing sysstring id=" + sysstringId);
            return false;
        }

        return true;
    }
}