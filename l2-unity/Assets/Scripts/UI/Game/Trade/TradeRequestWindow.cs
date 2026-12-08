using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

/// <summary>
/// Incoming trade request (Interlude <c>TradeWnd.HandleReceiveStartTrade</c>): the question is the shared
/// <see cref="DialogBoxWindow"/> in style 7, source <c>DialogShow(7, GetSystemMessage(100))</c> with
/// <c>DialogSetParamInt(10 * 1000)</c>. When the player answers, the zone is told with
/// <c>AnswerTradeRequest</c>; this class draws nothing of its own.
/// </summary>
public partial class TradeRequestWindow : L2PopupWindow
{
    private static TradeRequestWindow _instance;

    /// <summary>TradeWnd.uc <c>DialogSetParamInt(10 * 1000)</c>: the original gives the player 10 seconds.</summary>
    private const int TimeoutSeconds = 10;

    /// <summary>TradeWnd.uc <c>DIALOG_ID_TRADE_REQUEST = 0</c>.</summary>
    private const int DialogId = 0;

    /// <summary>sysstring 100: "$s1 has requested a trade. Do you wish to continue?".</summary>
    private const int SysMsgTradeRequest = 100;

    private string _requesterName = "";
    private int _senderId;
    private bool _dialogOpen;

    [Inject] private World _world;

    private World Worlds => _world != null ? _world : WorldApplyPacketServices.GameWorld;

    /// <summary>True while the question is on screen; tests assert the modal owns it.</summary>
    public bool IsDialogOpen => _dialogOpen;

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static TradeRequestWindow Instance => _instance;
}
