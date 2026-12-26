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
                // SystemMenuWnd.uc btnRestart: DialogBox style 4 with sysmsg 126, OK sends RequestRestart.
                SystemMenuExitConfirm.Flow.OnRestartClicked();
                break;
            case SystemMenuItemId.ExitGame:
                // SystemMenuWnd.uc btnQuit: DialogBox style 4 with sysmsg 125, OK quits.
                SystemMenuExitConfirm.Flow.OnExitClicked();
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