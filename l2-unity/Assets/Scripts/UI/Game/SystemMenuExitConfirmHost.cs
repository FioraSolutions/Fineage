using UnityEngine;

/// <summary>
/// Game-side <see cref="SystemMenuExitConfirmFlow.IHost"/>: the shared DialogBox, the sysmsg table,
/// retail <c>RequestRestart</c> through <see cref="ZoneCommands"/>, and the existing quit path.
/// </summary>
public sealed class SystemMenuExitConfirmHost : SystemMenuExitConfirmFlow.IHost
{
    public static readonly SystemMenuExitConfirmHost Instance = new SystemMenuExitConfirmHost();

    SystemMenuExitConfirmHost()
    {
    }

    public bool DialogInUse
    {
        get
        {
            DialogBoxWindow dialog = DialogBoxPacketServices.Dialog;
            return dialog != null && dialog.InUse;
        }
    }

    public void HideDialog()
    {
        DialogBoxPacketServices.Dialog?.HideDialog();
    }

    public bool ShowConfirm(int dialogId, string message, System.Action onOk, System.Action onCancel)
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        return dialog.ShowConfirmText(dialogId, message, (id, answer) => onOk?.Invoke(), id => onCancel?.Invoke());
    }

    public string SystemMessage(int id) => InterludeSystemMsgFormat.Format(id, "");

    public bool ZoneConnected
    {
        get
        {
            IZoneTransport transport = ZoneCommands.Transport;
            return transport != null && transport.Connected;
        }
    }

    public bool SendRestartRequest()
    {
        if (!ZoneConnected)
        {
            Debug.LogError("[SystemMenu] RequestRestart not sent: the zone connection is not open.");
            return false;
        }

        return ZoneCommands.Send(new RequestRestartCommand());
    }

    public void QuitGame()
    {
        IGameManager manager = NetGameHost.TryGet() ?? (IGameManager)GamePacketServices.Manager;
        if (manager != null)
            manager.QuitGame();
        else
            Application.Quit();
    }

    public void ShowSystemLine(string text) => NetChatFeed.NoteSystem(text);

    public void LogError(string message) => Debug.LogError(message);
}

/// <summary>The one Restart / Exit confirmation flow of the System Menu, shared with the RestartResponse handler.</summary>
public static class SystemMenuExitConfirm
{
    static SystemMenuExitConfirmFlow _flow;

    public static SystemMenuExitConfirmFlow Flow =>
        _flow ?? (_flow = new SystemMenuExitConfirmFlow(SystemMenuExitConfirmHost.Instance));

    /// <summary>Zone <c>RestartResponse</c> with <c>Ok = false</c>: show why and let the player try again.</summary>
    public static void OnRestartRefused(string code)
    {
        string text = Flow.OnRestartRefused(code);
        if (text == null)
        {
            Debug.LogWarning("[Net] restart refused " + code + " (no restart from the System Menu is pending).");
            return;
        }

        Debug.LogWarning("[Net] restart refused " + code + ": " + text);
        SystemMenuExitConfirmHost.Instance.ShowSystemLine(text);
    }
}
