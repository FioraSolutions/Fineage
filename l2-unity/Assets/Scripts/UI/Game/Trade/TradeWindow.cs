using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

/// <summary>
/// Interlude <c>TradeWnd</c>: the 256×471 exchange window from docs/ui-original/TradeWnd.json.
/// <para>
/// The plate <c>Trade_Back</c>, <c>InventoryList</c> (6×4), <c>MyList</c> (6×3), <c>OtherList</c> (6×3),
/// the <c>InvenWeight</c> readout, <c>MoveButton</c> and the OK / Cancel buttons are all placed by
/// <see cref="InterludeWindowLayout"/> from the xdat extract; this class binds the live trade session to
/// them and does nothing the original <c>TradeWnd.uc</c> does not do.
/// </para>
/// <para>
/// Nothing here decides an exchange: the zone is authoritative (distance, weight, slots, illegal items,
/// cancellation on death / logout / walk-away). The window sends the retail requests and draws the
/// confirms it receives (<c>TradeWnd.uc</c> OnClickButton / HandleTradeAddItem / HandleTradeOtherOK).
/// </para>
/// </summary>
public partial class TradeWindow : L2PopupWindow
{
    private static TradeWindow _instance;

    /// <summary>Interlude <c>TradeWnd</c> window name in interface.xdat / WindowLayouts.json.</summary>
    public const string LayoutName = "TradeWnd";

    /// <summary><c>TradeWnd.uc</c> list control names; they address <c>TradeWnd.&lt;name&gt;</c>.</summary>
    public const string InventoryListName = "InventoryList";
    public const string MyListName = "MyList";
    public const string OtherListName = "OtherList";

    private Label _targetNameLabel;
    private Label _invenWeightLabel;
    private VisualElement _invenWeightBox;
    private Button _okButton;
    private Button _cancelButton;
    private Button _moveButton;

    private VisualElement _inventoryList;
    private VisualElement _myList;
    private VisualElement _otherList;

    /// <summary>
    /// Retail indexes: <c>UIAPI_ITEMWINDOW.AddItem</c> appends on arrival and
    /// <c>FindItemWithServerID</c> resolves a stack so a second <c>TradeOwnAdd</c> for the same
    /// <c>ServerID</c> merges its count instead of adding a cell (TradeWnd.uc HandleTradeAddItem).
    /// </summary>
    private readonly List<TradeListSlot> _inventorySlots = new List<TradeListSlot>();
    private readonly List<TradeListSlot> _ownOfferSlots = new List<TradeListSlot>();
    private readonly List<TradeListSlot> _partnerOfferSlots = new List<TradeListSlot>();

    /// <summary>Server name of the partner (<c>TradeStart.partnerName</c>); the xdat labels are positional.</summary>
    private string _partnerName = "";

    /// <summary>
    /// <c>TradeWnd.InvenWeight</c>: the load the player carries, moved by what each list holds
    /// (<c>UIAPI_INVENWEIGHT.AddWeight</c> / <c>ReduceWeight</c>).
    /// </summary>
    private long _loadWeight;
    private long _ownOfferWeight;
    private long _partnerOfferWeight;
    private int _loadPercent;

    /// <summary>
    /// Confirm flags and the "the zone is closing me" flag. Split out so the close rule is testable: only a
    /// player close sends <c>RequestTradeDone</c>.
    /// </summary>
    private readonly TradeSessionState _session = new TradeSessionState();

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static TradeWindow Instance => _instance;
}
