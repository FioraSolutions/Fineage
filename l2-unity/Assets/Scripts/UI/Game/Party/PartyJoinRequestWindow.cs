using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Party invitation (Interlude <c>AskJoinParty</c>). The question is the shared
/// <see cref="DialogBoxWindow"/>: sysstring 66 ("$s1 has invited you to his/her party. Do you accept the
/// invitation?") with the 15 s answer window Mobius uses (<c>Player.REQUEST_TIMEOUT</c>) — the same modal
/// the trade request raises, so the HUD never carries two different invitation plates.
/// </summary>
public partial class PartyInvitationWindow : L2PopupWindow
{
    private static PartyInvitationWindow _instance;

    /// <summary>Error text names this window; the question itself is drawn by DialogBox.</summary>
    public const string LayoutName = "PartyInvitationWindow";

    /// <summary>Mobius CT0 <c>Player.REQUEST_TIMEOUT = 15</c> seconds for a pending invite.</summary>
    private const int TimeoutSeconds = 15;

    /// <summary>sysstring 66: party invitation.</summary>
    private const int SysMsgPartyInvitation = 66;

    private string _inviterName = "";
    private int _requestorObjectId;

    /// <summary>
    /// True while <b>this</b> invitation is the question on screen. The dialog gate owns the state; the window
    /// only asks it, so a dialog dismissed by its timeout cannot leave a stale "open" flag here.
    /// </summary>
    public bool IsDialogOpen =>
        DialogBoxPacketServices.Dialog != null && DialogBoxPacketServices.Dialog.IsShowing(DialogBoxIds.PartyInvitation);

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static PartyInvitationWindow Instance => _instance;
}
