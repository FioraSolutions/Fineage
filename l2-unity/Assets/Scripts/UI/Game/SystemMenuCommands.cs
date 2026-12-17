public static class SystemMenuCommands
{
    public static void Execute(SystemMenuItemId item)
    {
        switch (item)
        {
            case SystemMenuItemId.Community:
                GameWindowPacketServices.Html?.OnCommunityBoardHotkey();
                break;
            case SystemMenuItemId.Macro:
                InterludeSystemMenuNotImplemented.Log("btnMacro", InterludeSystemMenuNotImplemented.MacroDetail);
                NetChatFeed.NoteSystem("Macro window is not available in this client build yet.");
                break;
            case SystemMenuItemId.Help:
                InterludeSystemMenuNotImplemented.Log("btnHelpHtml", InterludeSystemMenuNotImplemented.HelpDetail);
                NetChatFeed.NoteSystem("Help is not available in this client build yet.");
                break;
            case SystemMenuItemId.Petition:
                InterludeSystemMenuNotImplemented.Log("btnPetition", InterludeSystemMenuNotImplemented.PetitionDetail);
                NetChatFeed.NoteSystem("Petition window is not available in this client build yet.");
                break;
            case SystemMenuItemId.Options:
                break;
            case SystemMenuItemId.Restart:
                SystemUIPacketServices.Exit.OpenWindow(false);
                break;
            case SystemMenuItemId.ExitGame:
                SystemUIPacketServices.Exit.OpenWindow(true);
                break;
        }
    }

    public static void OnMacroHotkey()
    {
        InterludeSystemMenuNotImplemented.Log("btnMacro", InterludeSystemMenuNotImplemented.MacroDetail);
        NetChatFeed.NoteSystem("Macro window is not available in this client build yet.");
    }

    public static void OnCommunityHotkey()
    {
        GameWindowPacketServices.Html?.OnCommunityBoardHotkey();
    }
}