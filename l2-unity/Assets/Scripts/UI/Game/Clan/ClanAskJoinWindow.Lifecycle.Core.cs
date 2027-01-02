using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class ClanAskJoinWindow : L2PopupWindow
{
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            ClanPacketServices.Bind(ask: this);
        }
        else
        {
            Destroy(this);
        }
    }

    void Start()
    {
        ClanPacketServices.Bind(ask: this);
    }

    public void Present(NetClanAskJoin ask)
    {
        _requestorObjectId = ask.RequestorObjectId;
        _requestorName = ask.RequestorName;
        _clanName = ask.ClanName;
        _hasInvitation = true;
        string body = FormatInvitationMessage(_requestorName, _clanName);
        if (_invitationText == null)
        {
            _pendingShow = true;
            _pendingText = body;
            return;
        }

        _invitationText.text = body;
        ShowWindow();
    }
}
