using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>ItemEnchantWnd</c> (256x401, <c>itemenchant_back</c>, <c>txtTitle</c>,
/// <c>ItemWnd</c> 6x9 grid, <c>btnOK</c>, <c>btnCancel</c>) laid out via
/// <see cref="InterludeWindowLayout"/> from <c>docs/ui-original/ItemEnchantWnd.json</c>.
/// </summary>
public partial class EnchantWindow : L2PopupWindow
{
    public const string LayoutName = "ItemEnchantWnd";
    public const string TitleTextName = "txtTitle";
    public const string ItemWndName = "ItemWnd";
    public const string OkButtonName = "btnOK";
    public const string CancelButtonName = "btnCancel";
    public const string AnimOverlayName = "EnchantAnimOverlay";

    private const float WaitAnimDuration = 0.75f;
    private const float ResultAnimDuration = 0.75f;
    private const float AnimOverlaySize = 216f;

    private static EnchantWindow _instance;

    private Label _textLabel;
    private VisualElement _itemWnd;
    private Button _okButton;
    private Button _cancelButton;
    private VisualElement _animElement;

    private readonly List<ItemEnchantListSlot> _slots = new List<ItemEnchantListSlot>();
    private readonly List<ItemInstance> _listedItems = new List<ItemInstance>();
    private readonly ItemEnchantSessionState _session = new ItemEnchantSessionState();

    private List<Texture2D> _loadingAnimWaitPng;
    private List<Texture2D> _loadingAnimSuccessPng;
    private List<Texture2D> _loadingAnimFailPng;

    private ItemInstance _scrollItem;
    private ItemInstance _selectItem;
    private bool _zoneWire;
    private bool _closingFromServer;
    private bool _frameCloseWired;
    private NetEnchantResult _pendingZoneResult;
    private Coroutine _animCoroutine;

    public bool AcceptsTarget
    {
        get { return _zoneWire && !_isWindowHidden && _session.CanSelect; }
    }

    public ItemEnchantSessionState Session
    {
        get { return _session; }
    }

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static EnchantWindow Instance
    {
        get { return _instance; }
    }
}
