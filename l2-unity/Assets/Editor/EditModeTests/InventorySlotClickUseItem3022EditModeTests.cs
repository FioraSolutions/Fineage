using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3022: Merchant/warehouse slots must transfer on double-click without also UseItem/Equip.
/// </summary>
public sealed class InventorySlotClickUseItem3022EditModeTests
{
    const int TestBagObjectId = 88022;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => 0;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            if (command == null)
                return false;
            Commands.Add(command);
            return true;
        }
    }

    sealed class RecordingDealerWindow : DealerWindow
    {
        public int DoubleClickCount;

        public override void EventDoubleClick(VisualElement slotElement)
        {
            DoubleClickCount++;
        }
    }

    SavedTableBindings _savedTables;
    IconManager _icons;
    RecordingZoneTransport _transport;
    IZoneTransport _previousTransport;
    GameObject _dispatcherGo;
    UnityMainThreadDispatcher _dispatcher;
    UnityMainThreadDispatcher _savedDispatcher;
    GameObject _uiHostGo;
    PanelSettings _panelSettings;
    GameObject _inventoryGo;
    PlayerInventory _inventory;
    GameObject _dealerGo;
    RecordingDealerWindow _dealer;
    GameObject _tooltipGo;

    [SetUp]
    public void SetUp()
    {
        _savedTables = SavedTableBindings.Capture();
        BootstrapItemTables();
        _icons = new IconManager();
        IconPacketServices.Bind(icons: _icons);
        _icons.Initialize();
        _icons.CacheIcons();

        _tooltipGo = new GameObject("tooltip-3022");
        ToolTipSimplePacketServices.Bind(_tooltipGo.AddComponent<ToolTipSimple>());

        _previousTransport = ZoneCommands.Transport;
        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);

        _savedDispatcher = (UnityMainThreadDispatcher)typeof(DispatcherPacketServices)
            .GetField("_dispatcher", StaticPrivate)
            .GetValue(null);
        _dispatcherGo = new GameObject("dispatcher-3022");
        _dispatcher = _dispatcherGo.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: _dispatcher);

        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _uiHostGo = new GameObject("ui-host");
        var doc = _uiHostGo.AddComponent<UIDocument>();
        doc.panelSettings = _panelSettings;

        _inventoryGo = new GameObject("inventory");
        _inventory = _inventoryGo.AddComponent<PlayerInventory>();
        SeedInventoryView();

        InventoryPacketServices.Bind(inventory: _inventory);

        _dealerGo = new GameObject("dealer");
        _dealer = _dealerGo.AddComponent<RecordingDealerWindow>();
        MerchantPacketServices.Bind(dealer: _dealer);
    }

    [TearDown]
    public void TearDown()
    {
        IconPacketServices.Bind(icons: null);
        _savedTables.Restore();

        ToolTipSimplePacketServices.Bind(window: null);
        if (_tooltipGo != null)
            UnityEngine.Object.DestroyImmediate(_tooltipGo);
        _tooltipGo = null;

        MerchantPacketServices.Bind(dealer: null);
        InventoryPacketServices.Bind(inventory: null, window: null);

        if (_dealerGo != null)
            UnityEngine.Object.DestroyImmediate(_dealerGo);
        if (_inventoryGo != null)
            UnityEngine.Object.DestroyImmediate(_inventoryGo);
        if (_uiHostGo != null)
            UnityEngine.Object.DestroyImmediate(_uiHostGo);
        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);

        typeof(DispatcherPacketServices)
            .GetField("_dispatcher", StaticPrivate)
            .SetValue(null, _savedDispatcher);
        if (_dispatcherGo != null)
            UnityEngine.Object.DestroyImmediate(_dispatcherGo);
        _dispatcherGo = null;
        _dispatcher = null;

        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
        else
            ZoneCommands.Clear();
    }

    [Test]
    public void CanUseItemOnClick_is_allowlist_in_one_place()
    {
        string path = Path.Combine(Application.dataPath,
            "Scripts/UI/Game/Inventory/InventorySlot.Clicks.Helpers.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("CanUseItemOnClick", source);
        StringAssert.Contains("SlotType.Inventory", source);
        StringAssert.Contains("HandleRightClick()", source);
        Assert.IsFalse(source.Contains("PriceSell"), "click guard must be allowlist, not dealer blocklist");
    }

    [Test]
    public void Bag_double_left_click_sends_one_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.Inventory, 0, attachToPanel: true);
        slot.AssignItem(CreateBagItem(TestBagObjectId));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(1, CountUseItemCommands());
        Assert.AreEqual(TestBagObjectId, ((UseItemCommand)_transport.Commands[0]).ObjectId);
    }

    [Test]
    public void Bag_right_click_sends_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.Inventory, 0, attachToPanel: true);
        slot.AssignItem(CreateBagItem(TestBagObjectId));

        RightClick(slot.SlotElement);

        Assert.AreEqual(1, CountUseItemCommands());
    }

    [Test]
    public void PriceSell_double_click_transfers_without_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 3, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90003, 1, 4, 0, 0, 0, 10, 57));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands());
        Assert.AreEqual(1, _dealer.DoubleClickCount);
    }

    [Test]
    public void PriceBuy_double_click_transfers_without_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceBuy, 1, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90004, 1, 4, 0, 0, 0, 10, 57));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands());
        Assert.AreEqual(1, _dealer.DoubleClickCount);
    }

    [Test]
    public void Warehouse_deposit_panel_PriceSell_with_real_objectId_double_click_does_not_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 2, attachToPanel: true);
        slot.AssignProduct(new Product(0, TestBagObjectId, 1, 4, 0, 0, 0, 0, 90012));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands(),
            "WH deposit inventory panel is PriceSell; double-click must transfer only");
        Assert.AreEqual(1, _dealer.DoubleClickCount);
    }

    [Test]
    public void Warehouse_withdraw_cart_PriceBuy_with_real_objectId_double_click_does_not_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceBuy, 0, attachToPanel: true);
        slot.AssignProduct(new Product(0, TestBagObjectId + 1, 1, 4, 0, 0, 0, 0, 90013));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands(),
            "WH withdraw cart is PriceBuy; double-click must transfer only");
        Assert.AreEqual(1, _dealer.DoubleClickCount);
    }

    [Test]
    public void SkillBar_slot_double_click_does_not_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.SkillBar, 2, attachToPanel: true);
        slot.AssignItem(CreateBagItem(TestBagObjectId));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands());
    }

    [Test]
    public void PriceSell_right_click_does_nothing()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 0, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90005, 1, 4, 0, 0, 0, 10, 57));

        RightClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands());
        Assert.AreEqual(0, _dealer.DoubleClickCount);
    }

    [Test]
    public void Replacing_slot_item_prevents_third_click_double_transfer()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 0, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90006, 1, 4, 0, 0, 0, 10, 57));

        DoubleLeftClick(slot.SlotElement);
        Assert.AreEqual(1, _dealer.DoubleClickCount);

        slot.AssignProduct(new Product(0, 90007, 1, 4, 0, 0, 0, 10, 57));
        LeftClick(slot.SlotElement);

        Assert.AreEqual(1, _dealer.DoubleClickCount);
        Assert.AreEqual(0, CountUseItemCommands());
    }

    [Test]
    public void PriceSell_shop_items_with_objectId_zero_reset_click_timing_on_itemId_change()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 0, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90010, 1, 4, 0, 0, 0, 10, 57));

        LeftClick(slot.SlotElement);
        Assert.AreEqual(0, _dealer.DoubleClickCount, "first click alone must not transfer");

        slot.AssignProduct(new Product(0, 90011, 1, 4, 0, 0, 0, 10, 57));
        LeftClick(slot.SlotElement);

        Assert.AreEqual(0, _dealer.DoubleClickCount,
            "after switching shop rows with objectId 0, prior click must not pair with the next");
        Assert.AreEqual(0, CountUseItemCommands());
    }

    [Test]
    public void Stackable_PriceSell_double_click_opens_no_UseItem()
    {
        InventorySlot slot = CreateSlot(SlotType.PriceSell, 0, attachToPanel: true);
        slot.AssignProduct(new Product(0, 90008, 25, 4, 0, 0, 0, 10, 57));

        DoubleLeftClick(slot.SlotElement);

        Assert.AreEqual(0, CountUseItemCommands());
        Assert.AreEqual(1, _dealer.DoubleClickCount);
    }

    [Test]
    public void Trade_window_uses_TradeListSlot_not_InventorySlot_for_double_click()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/UI/Game/Trade/TradeWindow.Slot.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("class TradeListSlot", source);
        Assert.IsFalse(source.Contains("UseItem"), "trade list must not route through InventorySlot.UseItem");
    }

    static void BootstrapItemTables()
    {
        var armorGrps = new ArmorgrpTable();
        armorGrps.Initialize();
        var weaponGrps = new WeapongrpTable();
        weaponGrps.Initialize();
        var etcItemGrps = new EtcItemgrpTable();
        etcItemGrps.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        var items = new ItemTable();
        items.Initialize();
        TablePacketServices.Bind(
            items: items,
            armorGrps: armorGrps,
            weaponGrps: weaponGrps,
            etcItemGrps: etcItemGrps,
            itemNames: itemNames);
        items.CacheItems();
    }

    readonly struct SavedTableBindings
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        public readonly ItemTable Items;
        public readonly ItemNameTable ItemNames;
        public readonly ArmorgrpTable ArmorGrps;
        public readonly WeapongrpTable WeaponGrps;
        public readonly EtcItemgrpTable EtcItemGrps;
        public readonly bool ItemsEditModeOverride;

        SavedTableBindings(
            ItemTable items,
            ItemNameTable itemNames,
            ArmorgrpTable armorGrps,
            WeapongrpTable weaponGrps,
            EtcItemgrpTable etcItemGrps,
            bool itemsEditModeOverride)
        {
            Items = items;
            ItemNames = itemNames;
            ArmorGrps = armorGrps;
            WeaponGrps = weaponGrps;
            EtcItemGrps = etcItemGrps;
            ItemsEditModeOverride = itemsEditModeOverride;
        }

        public static SavedTableBindings Capture()
        {
            Type services = typeof(TablePacketServices);
            return new SavedTableBindings(
                (ItemTable)services.GetField("_items", StaticPrivate).GetValue(null),
                (ItemNameTable)services.GetField("_itemNames", StaticPrivate).GetValue(null),
                (ArmorgrpTable)services.GetField("_armorGrps", StaticPrivate).GetValue(null),
                (WeapongrpTable)services.GetField("_weaponGrps", StaticPrivate).GetValue(null),
                (EtcItemgrpTable)services.GetField("_etcItemGrps", StaticPrivate).GetValue(null),
                (bool)services.GetField("_itemsEditModeOverride", StaticPrivate).GetValue(null));
        }

        public void Restore()
        {
            Type services = typeof(TablePacketServices);
            services.GetField("_items", StaticPrivate).SetValue(null, Items);
            services.GetField("_itemNames", StaticPrivate).SetValue(null, ItemNames);
            services.GetField("_armorGrps", StaticPrivate).SetValue(null, ArmorGrps);
            services.GetField("_weaponGrps", StaticPrivate).SetValue(null, WeaponGrps);
            services.GetField("_etcItemGrps", StaticPrivate).SetValue(null, EtcItemGrps);
            services.GetField("_itemsEditModeOverride", StaticPrivate).SetValue(null, ItemsEditModeOverride);
        }
    }

    static ItemInstance CreateBagItem(int objectId)
    {
        return new ItemInstance(objectId, CharacterInventory.AdenaItemId, ItemLocation.Inventory,
            0, 1, ItemCategory.Item, false, ItemSlot.none, 0, -1);
    }

    void SeedInventoryView()
    {
        var rows = new List<CharacterInventory.Row>
        {
            new CharacterInventory.Row
            {
                ObjectId = TestBagObjectId,
                ItemId = CharacterInventory.AdenaItemId,
                Count = 1,
                EnchantLevel = 0,
                EquippedSlot = -1,
                Kind = "etcitem"
            }
        };
        _inventory.ReplaceFromServer(rows, 1);
        EditModeMainThreadDispatcherHarness.Drain(_dispatcher);
        MethodInfo rebuild = typeof(PlayerInventory).GetMethod("RebuildViews", AnyInstance);
        Assert.IsNotNull(rebuild);
        rebuild.Invoke(_inventory, null);
    }

    InventorySlot CreateSlot(SlotType type, int position, bool attachToPanel)
    {
        var slotElement = new VisualElement { name = position + "_" + (int)type };
        slotElement.style.width = 32;
        slotElement.style.height = 32;
        slotElement.AddToClassList("slot-bg");
        var innerBg = new VisualElement();
        innerBg.AddToClassList("slot-bg");
        slotElement.Add(innerBg);

        if (attachToPanel)
        {
            var doc = _uiHostGo.GetComponent<UIDocument>();
            doc.rootVisualElement.Add(slotElement);
            slotElement.MarkDirtyRepaint();
        }

        var tab = new InventoryTab();
        var arr = new InventorySlot[position + 1];
        InventorySlot slot = new InventorySlot(position, slotElement, tab, type, rightMouseup: false, leftMouseUp: false);
        arr[position] = slot;
        tab.UpdateInventorySlots(arr);
        return slot;
    }

    static void LeftClick(VisualElement target)
    {
        DispatchMouse(target, EventType.MouseDown, 0);
        DispatchMouse(target, EventType.MouseUp, 0);
    }

    static void DoubleLeftClick(VisualElement target)
    {
        LeftClick(target);
        LeftClick(target);
    }

    static void RightClick(VisualElement target)
    {
        DispatchMouse(target, EventType.MouseDown, 1);
        DispatchMouse(target, EventType.MouseUp, 1);
    }

    static void DispatchMouse(VisualElement target, EventType type, int button)
    {
        var sys = new UnityEngine.Event
        {
            type = type,
            button = button,
            mousePosition = target.worldBound.center
        };

        if (type == EventType.MouseDown)
        {
            using MouseDownEvent evt = MouseDownEvent.GetPooled(sys);
            evt.target = target;
            target.SendEvent(evt);
            return;
        }

        using MouseUpEvent evtUp = MouseUpEvent.GetPooled(sys);
        evtUp.target = target;
        target.SendEvent(evtUp);
    }

    int CountUseItemCommands()
    {
        int count = 0;
        for (int i = 0; i < _transport.Commands.Count; i++)
        {
            if (_transport.Commands[i] is UseItemCommand)
                count++;
        }
        return count;
    }

}