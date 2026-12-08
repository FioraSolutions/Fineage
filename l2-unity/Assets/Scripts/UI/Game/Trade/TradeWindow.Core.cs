using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class TradeWindow : L2PopupWindow
{
    private PlayerInventory _boundInventory;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WireTradePacketServices();
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        SubscribeInventory();
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeUpdateInventoryItem</c> keeps InventoryList in step with the bag. The
    /// subscription follows the bound inventory, so a rebuilt bag component does not leave the list frozen.
    /// </summary>
    private void SubscribeInventory()
    {
        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (_boundInventory == inventory)
            return;

        if (_boundInventory != null)
            _boundInventory.InventoryChanged -= RefreshInventoryList;

        _boundInventory = inventory;
        if (_boundInventory == null)
        {
            Debug.LogError("[Trade] PlayerInventory is not bound — InventoryList will not refresh.");
            return;
        }

        _boundInventory.InventoryChanged += RefreshInventoryList;
        RefreshInventoryList();
    }

    private void OnDestroy()
    {
        if (_boundInventory != null)
            _boundInventory.InventoryChanged -= RefreshInventoryList;
        _boundInventory = null;
        if (_instance == this)
            _instance = null;
    }

    private void WireTradePacketServices()
    {
        TradePacketServices.Bind(trade: this);
    }
}
