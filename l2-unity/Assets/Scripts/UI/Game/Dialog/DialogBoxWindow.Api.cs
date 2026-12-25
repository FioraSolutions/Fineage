using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>
    /// Style 7 question with an OK / Cancel answer: <c>DialogShow(7, msg)</c> plus the caller's callbacks.
    /// <paramref name="timeoutSeconds"/> is <c>DialogSetParamInt(timeout * 1000)</c>.
    /// </summary>
    /// <returns>
    /// <c>false</c> when the modal is already showing another question, so the caller does not record the
    /// request as open. The original <c>DialogShow</c> logs "DialogBox in Use" and refuses the second dialog;
    /// it never lets the newcomer's callbacks replace the visible one's.
    /// </returns>
    public bool ShowConfirm(
        int id,
        string message,
        int timeoutSeconds,
        Action<int, string> onOk,
        Action<int> onCancel)
    {
        if (!CanShow("ShowConfirm id " + id))
            return false;

        _onOk = onOk;
        _onCancel = onCancel;
        _onCount = null;
        SetId(id);
        SetParamInt(timeoutSeconds * 1000);
        ShowDialog(DialogBoxStyle.Progress, message);
        // CanShow passed, so ShowDialog claimed the gate: the question is on screen and owns the callbacks.
        return true;
    }

    /// <summary>Style 1 / 5: one OK, no timeout (<c>DialogShow(1 | 5, msg)</c>).</summary>
    public bool ShowAlert(DialogBoxStyle style, string message, Action<int, string> onOk)
    {
        if (!CanShow("ShowAlert style " + (int)style))
            return false;

        _onOk = onOk;
        _onCancel = null;
        _onCount = null;
        SetParamInt(0);
        ShowDialog(style, message);
        // CanShow passed, so ShowDialog claimed the gate: the alert is on screen.
        return true;
    }

    /// <summary>
    /// Style 4 (<c>DIALOG_OKCancel</c> without timer or number pad): centred OK / Cancel question, e.g. the
    /// Restart / Exit confirmation. Same gate and callbacks as <see cref="ShowConfirm"/>.
    /// </summary>
    /// <returns><c>false</c> when the modal is already showing another question.</returns>
    public bool ShowConfirmText(
        int id,
        string message,
        Action<int, string> onOk,
        Action<int> onCancel)
    {
        if (!CanShow("ShowConfirmText id " + id))
            return false;

        _onOk = onOk;
        _onCancel = onCancel;
        _onCount = null;
        SetId(id);
        SetParamInt(0);
        ShowDialog(DialogBoxStyle.ConfirmText, message);
        // CanShow passed, so ShowDialog claimed the gate: the question is on screen and owns the callbacks.
        return true;
    }

    /// <summary>
    /// The <c>m_bInUse</c> gate from <c>DialogBox.uc ShowDialog</c>. Checked by every public entry point
    /// <b>before</b> it writes the id and callbacks: writing them first meant a second caller silently stole
    /// the visible question, so the player's OK answered for the wrong request.
    /// </summary>
    private bool CanShow(string what)
    {
        if (!_gate.InUse)
            return true;

        // The original logs "DialogBox in Use" and refuses the second dialog. Callers that can live with the
        // refusal (a trade request while a stack count is open) branch on the false return; the visible
        // dialog keeps its own id and callbacks because nothing was written yet.
        Debug.LogWarning(
            "[DialogBox] " + what + " refused: id " + _gate.Id + " (style " + _gate.Style + ") is still open.");
        return false;
    }
}