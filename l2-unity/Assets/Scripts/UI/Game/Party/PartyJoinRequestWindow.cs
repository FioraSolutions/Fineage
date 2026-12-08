using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

/// <summary>
/// Party invitation (Interlude <c>AskJoinParty</c>). The question is the shared
/// <see cref="DialogBoxWindow"/>: sysstring 66 ("$s1 has invited you to his/her party. Do you accept the
/// invitation?") with the 15 s answer window Mobius uses (<c>Player.REQUEST_TIMEOUT</c>) — the same modal
/// the trade request raises, so the HUD never carries two different invitation plates.
/// </summary>
public partial class PartyInvitationWindow : L2PopupWindow
{
    private static PartyInvitationWindow _instance;

    /// <summary>Mobius CT0 <c>Player.REQUEST_TIMEOUT = 15</c> seconds for a pending invite.</summary>
    private const int TimeoutSeconds = 15;

    /// <summary>sysstring 66: party invitation.</summary>
    private const int SysMsgPartyInvitation = 66;

    private string _inviterName = "";
    private int _requestorObjectId;
    private bool _dialogOpen;

    [Inject] private World _world;

    private World Worlds => _world != null ? _world : WorldApplyPacketServices.GameWorld;

    /// <summary>True while the question is on screen; tests assert the modal owns it.</summary>
    public bool IsDialogOpen => _dialogOpen;

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static PartyInvitationWindow Instance => _instance;
}
