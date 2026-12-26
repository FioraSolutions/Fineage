using System;

/// <summary>
/// System Menu → Restart / Exit Game, as Interlude <c>SystemMenuWnd.uc</c> does it:
/// <c>DialogHide(); DialogShow(4, GetSystemMessage(126|125)); DialogSetID(0|1)</c>, and on OK (event 1710)
/// <c>ExecRestart()</c> / <c>ExecQuit()</c>.
/// <para>
/// The flow owns the three guards the menu needs: a second click on the same row while its question is up
/// does not raise a second dialog, a Restart confirmed while the previous <c>RequestRestart</c> is still
/// unanswered does not send again, and a refused restart clears the pending state so the player can retry.
/// </para>
/// </summary>
public sealed class SystemMenuExitConfirmFlow
{
    /// <summary>SystemMenuWnd.uc <c>btnQuit</c>: <c>GetSystemMessage(125)</c> — "Do you wish to exit the game?".</summary>
    public const int ExitQuestionSysMsg = 125;

    /// <summary>SystemMenuWnd.uc <c>btnRestart</c>: <c>GetSystemMessage(126)</c> — "Do you wish to exit to the character select screen?".</summary>
    public const int RestartQuestionSysMsg = 126;

    /// <summary>"You cannot restart while in combat."</summary>
    public const int RestartInCombatSysMsg = 102;

    /// <summary>"You may not restart in this location."</summary>
    public const int RestartLocationSysMsg = 779;

    /// <summary>
    /// Dialog ids of the Restart / Exit questions. <c>DialogBoxIds</c> 0..2 belong to trade and party, and the
    /// modal is shared, so these must not collide with them.
    /// </summary>
    public const int RestartDialogId = 3;
    public const int ExitDialogId = 4;

    public enum Kind
    {
        Restart,
        Exit
    }

    /// <summary>What the flow needs from the game: the shared DialogBox, the sysmsg table, the zone and the quit path.</summary>
    public interface IHost
    {
        /// <summary>True while any question owns the shared DialogBox.</summary>
        bool DialogInUse { get; }

        /// <summary><c>DialogHide()</c>: closes the open question without answering it (no OK / Cancel callback).</summary>
        void HideDialog();

        /// <summary>Style 4 OK / Cancel question. False when the modal refused it.</summary>
        bool ShowConfirm(int dialogId, string message, Action onOk, Action onCancel);

        /// <summary>The sysmsg row text.</summary>
        string SystemMessage(int id);

        /// <summary>Sends retail <c>RequestRestart</c>. False when nothing was sent.</summary>
        bool SendRestartRequest();

        /// <summary>True while the zone connection that answers <c>RequestRestart</c> is open.</summary>
        bool ZoneConnected { get; }

        /// <summary><c>ExecQuit()</c>.</summary>
        void QuitGame();

        /// <summary>A system line in the chat, where server system messages are shown.</summary>
        void ShowSystemLine(string text);

        /// <summary>A failure that must not be swallowed (missing dialog, unsent request).</summary>
        void LogError(string message);
    }

    readonly IHost _host;
    Kind? _open;
    bool _restartPending;
    bool _quitRequested;

    public SystemMenuExitConfirmFlow(IHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>True while the Restart or Exit question raised by this flow is on screen.</summary>
    public bool ConfirmOpen => _open.HasValue;

    /// <summary>True between a confirmed Restart and its <c>RestartResponse</c>.</summary>
    public bool RestartPending => _restartPending;

    public void OnRestartClicked() => Ask(Kind.Restart);

    public void OnExitClicked() => Ask(Kind.Exit);

    void Ask(Kind kind)
    {
        if (kind == Kind.Restart && _restartPending && !_host.ZoneConnected)
        {
            // The zone connection dropped before RestartResponse came back; nothing will answer it.
            _restartPending = false;
        }

        if (kind == Kind.Restart && _restartPending)
        {
            // The server has not answered the previous RequestRestart yet; asking again would send a second one.
            return;
        }

        if (_open == kind && _host.DialogInUse)
        {
            // Double click on the same row: the question is already up, keep it as it is.
            return;
        }

        if (_host.DialogInUse)
        {
            // SystemMenuWnd.uc calls DialogHide() before DialogShow: another open question (trade, party, or
            // the other Restart / Exit question) is closed without an answer and this question takes the modal.
            // Refusing instead would make the click look dead.
            _host.HideDialog();
        }

        _open = null;

        int sysMsg = kind == Kind.Restart ? RestartQuestionSysMsg : ExitQuestionSysMsg;
        int dialogId = kind == Kind.Restart ? RestartDialogId : ExitDialogId;
        string message = _host.SystemMessage(sysMsg);
        bool shown = _host.ShowConfirm(
            dialogId,
            message,
            () => OnConfirmed(kind),
            () => OnCancelled(kind));
        if (!shown)
        {
            _host.LogError(
                "[SystemMenu] " + kind + " confirmation (sysmsg " + sysMsg + ") was not shown: DialogBox refused it.");
            return;
        }

        _open = kind;
    }

    void OnConfirmed(Kind kind)
    {
        if (_open != kind)
            return;
        _open = null;

        if (kind == Kind.Exit)
        {
            if (_quitRequested)
                return;
            _quitRequested = true;
            _host.QuitGame();
            return;
        }

        if (_restartPending)
            return;

        _restartPending = true;
        if (!_host.SendRestartRequest())
        {
            // Nothing reached the server, so no RestartResponse will come: do not stay pending forever.
            _restartPending = false;
            _host.LogError("[SystemMenu] RequestRestart was not sent, so the restart confirmation cannot complete.");
        }
    }

    void OnCancelled(Kind kind)
    {
        if (_open == kind)
            _open = null;
    }

    /// <summary>
    /// Zone <c>RestartResponse</c> refused the restart. Clears the pending state and returns the sysmsg text
    /// the player must see, or null when this response does not belong to a restart asked from the menu.
    /// </summary>
    public string OnRestartRefused(string code)
    {
        if (!_restartPending)
            return null;

        _restartPending = false;
        return RefusalText(code);
    }

    /// <summary>Zone <c>RestartResponse</c> accepted the restart.</summary>
    public void OnRestartAccepted()
    {
        _restartPending = false;
    }

    /// <summary>The zone session went away; a pending restart will never be answered.</summary>
    public void OnSessionLost()
    {
        _restartPending = false;
        _quitRequested = false;
        _open = null;
    }

    /// <summary>
    /// The refusal as the retail client words it. The zone sends a code (<c>RestartProtocol</c>), the player
    /// gets the Interlude sysmsg for that gate.
    /// </summary>
    public string RefusalText(string code)
    {
        switch (code)
        {
            case "restart_combat":
                return _host.SystemMessage(RestartInCombatSysMsg);
            case "restart_festival":
                return _host.SystemMessage(RestartLocationSysMsg);
            case "restart_enchant":
                return "You cannot restart while enchanting an item.";
            case "restart_store":
                return "You cannot restart while operating a private store or workshop.";
            case "restart_save_failed":
                return "Restart failed: the character could not be saved.";
            case "restart_account":
            case "restart_not_in_world":
                return "Restart failed (" + code + ").";
            default:
                _host.LogError("[SystemMenu] restart refused with unknown code '" + code + "'.");
                return "Restart failed (" + code + ").";
        }
    }
}
