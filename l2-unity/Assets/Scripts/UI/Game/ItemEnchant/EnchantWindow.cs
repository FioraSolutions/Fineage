using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow : L2PopupWindow
{
    private static EnchantWindow _instance;

    private readonly List<EnchantSlot> _slots = new List<EnchantSlot>(InterludeItemEnchantWnd.GridCapacity);
    private readonly InterludeItemEnchantWnd.State _state = new InterludeItemEnchantWnd.State();

    private VisualElement _body;
    private VisualElement _itemWnd;
    private Label _textLabel;
    private Button _btnOk;
    private Button _btnCancel;
    private VisualElement _animElement;

    private List<Texture2D> _loadingAnimWaitPng;
    private List<Texture2D> _loadingAnimSuccessPng;
    private List<Texture2D> _loadingAnimFailPng;

    private Coroutine _animCoroutine;
    private ItemInstance _scrollItem;
    private ItemInstance _selectItem;
    private int _selectedSlotIndex = -1;
    private bool _closingFromServer;
    private bool _frameCloseWired;
    private bool _layoutReady;
    private NetEnchantResult _pendingZoneResult;

    public bool AcceptsTarget
    {
        get { return _state.AcceptsTarget && !_isWindowHidden; }
    }

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static EnchantWindow Instance
    {
        get { return _instance; }
    }
}
