using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>
    /// Style 7 question with an OK / Cancel answer: <c>DialogShow(7, msg)</c> plus the caller's callbacks.
    /// <paramref name="timeoutSeconds"/> is <c>DialogSetParamInt(timeout * 1000)</c>.
    /// </summary>
    public void ShowConfirm(
        int id,
        string message,
        int timeoutSeconds,
        Action<int, string> onOk,
        Action<int> onCancel)
    {
        _onOk = onOk;
        _onCancel = onCancel;
        _onCount = null;
        SetId(id);
        SetParamInt(timeoutSeconds * 1000);
        ShowDialog(DialogBoxStyle.Progress, message);
    }

    /// <summary>Style 1 / 5: one OK, no timeout (<c>DialogShow(1 | 5, msg)</c>).</summary>
    public void ShowAlert(DialogBoxStyle style, string message, Action<int, string> onOk)
    {
        _onOk = onOk;
        _onCancel = null;
        _onCount = null;
        SetParamInt(0);
        ShowDialog(style, message);
    }

    /// <summary>
    /// <c>MakeFullSystemMsg(GetSystemMessage(id), name, "")</c>: the sysstring with its <c>$s1</c> filled in
    /// and the remaining placeholders dropped, so no raw token is ever painted.
    /// </summary>
    public static string FormatSystemMessage(int sysstringId, string s1, string s2 = "")
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null)
        {
            Debug.LogError("[DialogBox] SystemMessageTable missing — sysstring " + sysstringId + " cannot render.");
            return "";
        }

        SystemMessageDat message = table.GetSystemMessage(sysstringId);
        if (message == null || string.IsNullOrEmpty(message.Message))
        {
            Debug.LogError("[DialogBox] sysstring " + sysstringId + " is not in the message table.");
            return "";
        }

        string text = message.Message;
        text = text.Replace("$s1", s1 ?? "");
        text = text.Replace("$s2", s2 ?? "");
        // MakeFullSystemMsg passes "" for the unused slots; an unfilled numeric token would print as "$s3".
        for (int i = 3; i <= 9; i++)
            text = text.Replace("$s" + i, "");

        text = text.Replace("$c1", "");
        text = text.Replace("$c2", "");
        return text;
    }
}
