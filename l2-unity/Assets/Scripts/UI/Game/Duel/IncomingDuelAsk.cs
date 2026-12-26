using System;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Incoming duel challenge (zone <c>DuelEvent</c> Ask = Mobius ExDuelAskStart), Interlude
/// <c>DuelManager.uc HandleDuelAskStart</c> (#2947).
///
/// Retail: when <c>GetOptionBool("Game", "IsRejectingDuel")</c> is set, no dialog is shown and the client
/// answers the ask with a decline; otherwise it shows the style-7 question (sysmsg 1938 for a 1v1 duel,
/// 1939 for a party duel) with a 10 s timer, and OK / Cancel / timeout answer accept / decline.
///
/// The decline sent here is always the normal decline (response 0). It is never -1: the backend sets a
/// session-sticky <c>DuelRefuse</c> on -1, which would keep refusing duel asks for the rest of the session
/// even after the player turns Decline Duels off.
/// </summary>
public sealed class IncomingDuelAsk
{
    /// <summary>DuelManager.uc <c>DIALOG_ASK_START</c> timer: <c>DialogSetParamInt(10 * 1000)</c>.</summary>
    public const int TimeoutSeconds = 10;

    public const int SysMsgDuelChallenge = 1938;
    public const int SysMsgPartyDuelChallenge = 1939;

    /// <summary>Normal decline (DuelCommandNetMsg.Response 0).</summary>
    public const int DeclineResponse = 0;
    /// <summary>Accept (DuelCommandNetMsg.Response 1).</summary>
    public const int AcceptResponse = 1;

    /// <summary>Shows the question; returns false when the shared DialogBox is busy (nothing is answered).</summary>
    public delegate bool ShowQuestion(string requesterName, bool party, Action onAccept, Action onDecline);

    static readonly IncomingDuelAsk Shared = new IncomingDuelAsk(ShowOnDialogBox, SendAnswerToZone);

    readonly ShowQuestion _showQuestion;
    readonly Action<bool, int> _sendAnswer;

    public IncomingDuelAsk(ShowQuestion showQuestion, Action<bool, int> sendAnswer)
    {
        _showQuestion = showQuestion ?? throw new ArgumentNullException(nameof(showQuestion));
        _sendAnswer = sendAnswer ?? throw new ArgumentNullException(nameof(sendAnswer));
    }

    /// <summary>Zone dispatch entry: one incoming <c>DuelEvent</c> Ask, on the main thread.</summary>
    public static void HandleIncoming(DuelEventNetMsg ask) => Shared.Handle(ask);

    /// <summary>Handles one incoming ask. The applied Decline Duels flag is read for every ask.</summary>
    public void Handle(DuelEventNetMsg ask)
    {
        if (ask == null || ask.Kind != DuelEventKind.Ask)
            return;

        bool party = ask.Party;
        if (AppliedGameOptions.DeclineDuels())
        {
            _sendAnswer(party, DeclineResponse);
            return;
        }

        string name = ask.Name ?? "";
        bool shown = _showQuestion(
            name,
            party,
            () => _sendAnswer(party, AcceptResponse),
            () => _sendAnswer(party, DeclineResponse));
        if (!shown)
        {
            // Same as the party invitation and trade request: a busy modal refuses the question and the
            // retail client answers nothing, so the challenger's ask expires.
            Debug.LogWarning(
                "[Duel] challenge from '" + name + "' (party=" + party + ") not shown: DialogBox is in use.");
        }
    }

    static bool ShowOnDialogBox(string requesterName, bool party, Action onAccept, Action onDecline)
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        int messageId = party ? SysMsgPartyDuelChallenge : SysMsgDuelChallenge;
        return dialog.ShowConfirm(
            DialogBoxIds.DuelAsk,
            InterludeSystemMsgFormat.Format(messageId, requesterName),
            TimeoutSeconds,
            (id, answer) => onAccept(),
            id => onDecline());
    }

    static void SendAnswerToZone(bool party, int response)
    {
        NetSession session = NetSession.TryGetBound();
        if (session == null)
        {
            Debug.LogError("[Duel] answer response=" + response + " party=" + party + " not sent: no bound NetSession.");
            return;
        }
        _ = session.SendDuelAnswer(party, response);
    }
}
