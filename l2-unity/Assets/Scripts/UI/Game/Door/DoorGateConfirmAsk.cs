using System;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Clan hall / castle gate open-close confirmation (Mobius system messages 1140 / 1141, #3596).
/// Uses the shared <see cref="SystemMessageWindow"/> yes/no dialog, same as resurrection and wedding engage.
/// </summary>
public sealed class DoorGateConfirmAsk
{
    /// <summary>"Would you like to open the gate?"</summary>
    public const int SysMsgOpenGate = 1140;
    /// <summary>"Would you like to close the gate?"</summary>
    public const int SysMsgCloseGate = 1141;

    public delegate bool ShowQuestion(string messageText, Action onYes, Action onNo);
    public delegate void SendAnswer(int response);

    static readonly DoorGateConfirmAsk Shared =
        new DoorGateConfirmAsk(ShowOnSystemMessageWindow, SendAnswerToZone);

    readonly ShowQuestion _showQuestion;
    readonly SendAnswer _sendAnswer;

    public DoorGateConfirmAsk(ShowQuestion showQuestion, SendAnswer sendAnswer)
    {
        _showQuestion = showQuestion ?? throw new ArgumentNullException(nameof(showQuestion));
        _sendAnswer = sendAnswer ?? throw new ArgumentNullException(nameof(sendAnswer));
    }

    public static bool IsGateConfirmMessage(int systemMessageId) =>
        systemMessageId == SysMsgOpenGate || systemMessageId == SysMsgCloseGate;

    public static void HandleFromSystemMessage(int systemMessageId, string resolvedText) =>
        Shared.Handle(systemMessageId, resolvedText);

    public void Handle(int systemMessageId, string resolvedText)
    {
        if (!IsGateConfirmMessage(systemMessageId))
            return;

        string prompt = ResolvePrompt(systemMessageId, resolvedText);
        (Action onYes, Action onNo) = CreateOneShotAnswerActions();
        bool shown = _showQuestion(prompt, onYes, onNo);
        if (!shown)
            Debug.LogWarning("[DoorGate] confirm sysmsg " + systemMessageId + " not shown: SystemMessageWindow unavailable.");
    }

    (Action Yes, Action No) CreateOneShotAnswerActions()
    {
        bool answered = false;
        void SendOnce(int response)
        {
            if (answered)
                return;
            answered = true;
            _sendAnswer(response);
        }

        return (
            () => SendOnce(DoorGateAnswerNetMsg.Yes),
            () => SendOnce(DoorGateAnswerNetMsg.No));
    }

    public static string ResolvePrompt(int systemMessageId, string resolvedText)
    {
        if (!string.IsNullOrEmpty(resolvedText))
            return resolvedText;
        return InterludeSystemMsgFormat.Format(systemMessageId, "");
    }

    /// <summary>
    /// Cancel uses <see cref="SystemMessageWindow.OnButtonClosed"/> (<c>CancelButton</c>). Unlike
    /// <see cref="DialogBoxWindow"/>, this window is not pushed onto the Escape stack, so Escape alone
    /// does not dismiss it or send a decline.
    /// </summary>
    static bool ShowOnSystemMessageWindow(string messageText, Action onYes, Action onNo)
    {
        SystemMessageWindow window = SystemMessagePacketServices.Window;
        if (window == null)
        {
            Debug.LogError("[DoorGate] SystemMessageWindow is not bound.");
            return false;
        }

        window.ClearDialogHandlers();
        Action yesHandler = null;
        Action noHandler = null;
        var wired = true;

        void UnwireHandlers()
        {
            if (!wired)
                return;
            wired = false;
            if (yesHandler != null)
                window.OnButtonOk -= yesHandler;
            if (noHandler != null)
                window.OnButtonClosed -= noHandler;
            yesHandler = null;
            noHandler = null;
        }

        yesHandler = () =>
        {
            UnwireHandlers();
            onYes();
        };
        noHandler = () =>
        {
            UnwireHandlers();
            onNo();
        };

        window.OnButtonOk += yesHandler;
        window.OnButtonClosed += noHandler;
        window.ShowWindowDialogYesOrNot(messageText);
        return true;
    }

    static void SendAnswerToZone(int response) =>
        ZoneCommands.Send(new DoorGateAnswerCommand(response));
}