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
            // Start can run before the bag component exists; a list that never refreshes is a bug the
            // moment a trade opens, and TradeWnd then has no InventoryList source at all.
            throw new InterludeDataMissingException(
                "inventory", "PlayerInventory", "InventoryPacketServices",
                "TradeWnd.InventoryList has no bag to mirror, so the list would never refresh.");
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
