using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>#2081 — InventoryWnd QuestItem list (tab slots, drag rules, ItemCount, use path B).</summary>
public sealed class QuestInventoryWnd2081EditModeTests
{
    const int DarinsLetterId = 687;
    const int HealingPotionId = 1061;
    const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    readonly List<GameObject> _spawned = new List<GameObject>();
    GameObject _tabHostWindow;
    SavedTableBindings _savedTables;
    UnityMainThreadDispatcher _savedDispatcher;
    SystemMessageTable _savedSystemMessages;
    VisualElement _hudRoot;
    PanelSettings _panelSettings;
    IPanel _panel;

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new List<INetworkCommand>();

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

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    [SetUp]
    public void SetUp()
    {
        _savedTables = SavedTableBindings.Capture();
        _savedDispatcher = DispatcherBinding.Capture();
        _savedSystemMessages = TablePacketServices.SystemMessages;
        BootstrapItemTables();
        BootstrapIcons();
    }

    [TearDown]
    public void TearDown()
    {
        ZoneCommands.Unbind();
        _savedTables.Restore();
        DispatcherBinding.Restore(_savedDispatcher);
        if (_savedSystemMessages != null)
            TablePacketServices.Bind(systemMessages: _savedSystemMessages);
        IconPacketServices.Bind(icons: null);
        InventoryPacketServices.Bind(window: null);

        if (_hudRoot != null)
            _hudRoot.RemoveFromHierarchy();
        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);
        _hudRoot = null;
        _panel = null;
        _panelSettings = null;

        FieldInfo systemMsgInstance = typeof(SystemMsgWindow).GetField("_instance", AnyStatic);
        if (systemMsgInstance != null)
            systemMsgInstance.SetValue(null, null);

        if (_tabHostWindow != null)
        {
            UnityEngine.Object.DestroyImmediate(_tabHostWindow);
            _tabHostWindow = null;
        }
        foreach (GameObject go in _spawned)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _spawned.Clear();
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

    static void BootstrapIcons()
    {
        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        icons.Initialize();
        icons.CacheIcons();
        icons.CacheOtherIcons();
    }

    static void DrainMainThreadDispatcher(UnityMainThreadDispatcher dispatcher)
    {
        MethodInfo update = typeof(UnityMainThreadDispatcher).GetMethod(
            "Update",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(update);
        update.Invoke(dispatcher, null);
    }

    UnityMainThreadDispatcher BindEditModeDispatcher(string name)
    {
        var dispatcherGo = new GameObject(name);
        _spawned.Add(dispatcherGo);
        UnityMainThreadDispatcher dispatcher = dispatcherGo.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: dispatcher);
        return dispatcher;
    }

    static void PinSystemMsgSingleton(SystemMsgWindow system)
    {
        FieldInfo instanceField = typeof(SystemMsgWindow).GetField("_instance", AnyStatic);
        Assert.IsNotNull(instanceField, "SystemMsgWindow._instance");
        instanceField.SetValue(null, system);
        Assert.AreSame(system, SystemMsgWindow.Ensure());
    }

    static void DrainSystemMsgPending(SystemMsgWindow system)
    {
        var pending = (List<string>)GetField(system, "_pending");
        if (pending == null || pending.Count == 0)
            return;
        Assert.IsTrue((bool)GetField(system, "_ready"), "SystemMsgWindow must stay ready while draining pending lines.");
        Assert.IsNotNull(GetField(system, "_content"), "SystemMsgContent must stay wired while draining pending lines.");
        MethodInfo appendNow = typeof(SystemMsgWindow).GetMethod("AppendLineNow", AnyInstance);
        Assert.IsNotNull(appendNow, "SystemMsgWindow.AppendLineNow");
        var batch = pending.ToArray();
        pending.Clear();
        foreach (string line in batch)
            appendNow.Invoke(system, new object[] { line });
    }

    VisualElement AttachHudRoot()
    {
        if (_panel == null)
        {
            Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            Assert.IsNotNull(panelType, "UI Toolkit Panel type not found.");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel not found.");
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme.tss must load.");
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = 640;
            _panel.visualTree.style.height = 480;
        }

        _hudRoot = new VisualElement { name = "QuestInventory2081HudRoot" };
        _hudRoot.style.width = 400;
        _hudRoot.style.height = 400;
        _panel.visualTree.Add(_hudRoot);
        return _hudRoot;
    }

    static void RunSystemMsgBuildWindow(SystemMsgWindow system, VisualElement root)
    {
        typeof(L2Window).GetMethod("EnsureAssetsLoaded", AnyInstance | BindingFlags.Public)?.Invoke(system, null);
        MethodInfo build = typeof(SystemMsgWindow).GetMethod("BuildWindow", AnyInstance);
        Assert.IsNotNull(build, "SystemMsgWindow.BuildWindow");
        var routine = (IEnumerator)build.Invoke(system, new object[] { root });
        while (routine != null && routine.MoveNext())
        {
        }

        Assert.IsTrue((bool)GetField(system, "_ready"), "SystemMsgWindow must be ready after BuildWindow.");
        Assert.IsNotNull(GetField(system, "_content"), "SystemMsgContent must be wired after BuildWindow.");
    }

    static object GetField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.IsNotNull(field, target.GetType().Name + "." + name);
        return field.GetValue(target);
    }

    readonly struct SavedTableBindings
    {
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
                (ItemTable)services.GetField("_items", AnyStatic).GetValue(null),
                (ItemNameTable)services.GetField("_itemNames", AnyStatic).GetValue(null),
                (ArmorgrpTable)services.GetField("_armorGrps", AnyStatic).GetValue(null),
                (WeapongrpTable)services.GetField("_weaponGrps", AnyStatic).GetValue(null),
                (EtcItemgrpTable)services.GetField("_etcItemGrps", AnyStatic).GetValue(null),
                (bool)services.GetField("_itemsEditModeOverride", AnyStatic).GetValue(null));
        }

        public void Restore()
        {
            Type services = typeof(TablePacketServices);
            services.GetField("_items", AnyStatic).SetValue(null, Items);
            services.GetField("_itemNames", AnyStatic).SetValue(null, ItemNames);
            services.GetField("_armorGrps", AnyStatic).SetValue(null, ArmorGrps);
            services.GetField("_weaponGrps", AnyStatic).SetValue(null, WeaponGrps);
            services.GetField("_etcItemGrps", AnyStatic).SetValue(null, EtcItemGrps);
            services.GetField("_itemsEditModeOverride", AnyStatic).SetValue(null, ItemsEditModeOverride);
        }
    }

    static class DispatcherBinding
    {
        public static UnityMainThreadDispatcher Capture() =>
            (UnityMainThreadDispatcher)typeof(DispatcherPacketServices)
                .GetField("_dispatcher", AnyStatic)
                .GetValue(null);

        public static void Restore(UnityMainThreadDispatcher previous) =>
            typeof(DispatcherPacketServices)
                .GetField("_dispatcher", AnyStatic)
                .SetValue(null, previous);
    }

    static CharacterInventory.Row Row(int objectId, int itemId, string kind, int equippedSlot = -1)
    {
        return new CharacterInventory.Row
        {
            ObjectId = objectId,
            ItemId = itemId,
            Count = 1,
            EnchantLevel = 0,
            EquippedSlot = equippedSlot,
            BodySlot = equippedSlot >= 0 ? "rhand" : "none",
            Kind = kind
        };
    }

    static InventoryTab NewQuestTab()
    {
        var tab = new InventoryTab();
        tab.SetFilterCategories(new List<ItemCategory> { ItemCategory.Quest });
        return tab;
    }

    static InventoryTab NewItemTab()
    {
        var tab = new InventoryTab();
        tab.MainTab = true;
        return tab;
    }

    static int SlotArrayLength(InventoryTab tab)
    {
        FieldInfo field = typeof(InventoryTab).GetField("_inventorySlots", AnyInstance);
        var slots = (InventorySlot[])field.GetValue(tab);
        return slots?.Length ?? 0;
    }

    static InventorySlot SlotAt(InventoryTab tab, int position)
    {
        FieldInfo field = typeof(InventoryTab).GetField("_inventorySlots", AnyInstance);
        var slots = (InventorySlot[])field.GetValue(tab);
        return slots[position];
    }

    void InitTabSlots(InventoryTab tab)
    {
        _tabHostWindow = new GameObject("inv-window-2081");
        var window = _tabHostWindow.AddComponent<InventoryWindow>();
        InventoryPacketServices.Bind(window: window);

        VisualTreeAsset page = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTab");
        Assert.IsNotNull(page);
        VisualElement pageRoot = page.Instantiate();
        VisualTreeAsset slotTemplate = Resources.Load<VisualTreeAsset>(L2InventoryUiAssets.InventoryBagSlot);
        Assert.IsNotNull(slotTemplate);
        SetField(window, "_inventorySlotTemplate", slotTemplate);

        VisualElement host = new VisualElement();
        tab.Initialize(host, pageRoot, new VisualElement(), initEmpty: true, isSwitchTab: false);
    }

    [Test]
    public void Quest_tab_creates_250_slots_once_and_item_tab_81()
    {
        InventoryTab quest = NewQuestTab();
        InitTabSlots(quest);
        Assert.AreEqual(InventoryWindow.QuestItemWindowMax, SlotArrayLength(quest));
        int before = SlotArrayLength(quest);
        quest.SetItemList(new List<ItemInstance>());
        Assert.AreEqual(before, SlotArrayLength(quest));

        InventoryTab item = NewItemTab();
        InitTabSlots(item);
        Assert.AreEqual(InventoryWindow.PLAYER_INVENTORY_SIZE, SlotArrayLength(item));
    }

    [Test]
    public void Thirty_quest_items_bind_through_slot_29()
    {
        InventoryTab quest = NewQuestTab();
        InitTabSlots(quest);
        var items = new List<ItemInstance>();
        for (int i = 0; i < 30; i++)
            items.Add(NetGearSession.ToItemInstance(Row(9000 + i, DarinsLetterId, "quest"), i));
        quest.SetItemList(items);
        ItemInstance at29 = quest.GetInventorySlotByPosition(29);
        Assert.NotNull(at29);
        Assert.AreEqual(DarinsLetterId, at29.ItemId);
    }

    [Test]
    public void Clearing_quest_tab_removes_icons()
    {
        InventoryTab quest = NewQuestTab();
        InitTabSlots(quest);
        quest.SetItemList(new List<ItemInstance>
        {
            NetGearSession.ToItemInstance(Row(5002, DarinsLetterId, "quest"), 0)
        });
        Assert.False(SlotAt(quest, 0).IsEmpty);
        quest.SetItemList(new List<ItemInstance>());
        Assert.IsTrue(SlotAt(quest, 0).IsEmpty);
    }

    [Test]
    public void Cross_tab_bag_drop_is_blocked()
    {
        var itemSlot = new InventorySlot(0, new VisualElement(), NewItemTab(), SlotType.Inventory, false);
        var questSlot = new InventorySlot(1, new VisualElement(), NewQuestTab(), SlotType.Inventory, false);
        Assert.IsTrue(InventoryBagDragRules.BlocksCrossTab(itemSlot, questSlot));
        Assert.IsFalse(InventoryBagDragRules.BlocksCrossTab(itemSlot,
            new InventorySlot(2, new VisualElement(), NewItemTab(), SlotType.Inventory, false)));
    }

    [Test]
    public void Tab_switch_cancels_inventory_drag_without_command()
    {
        var managerGo = new GameObject("slot-mgr-2081");
        _spawned.Add(managerGo);
        L2SlotManager manager = managerGo.AddComponent<L2SlotManager>();
        var source = new InventorySlot(0, new VisualElement(), NewQuestTab(), SlotType.Inventory, false);
        manager.SetDraggedSlot(source);
        manager.CancelInventoryDragIfAny();
        FieldInfo dragged = typeof(L2SlotManager).GetField("_draggedSlot", AnyInstance);
        Assert.IsNull(dragged.GetValue(manager));
    }

    [Test]
    public void Quest_item_use_sends_single_UseItemCommand()
    {
        var transport = new RecordingZoneTransport();
        ZoneCommands.Bind(transport);
        UnityMainThreadDispatcher dispatcher = BindEditModeDispatcher("dispatcher-2081-use");

        var go = new GameObject("inv-2081-use");
        _spawned.Add(go);
        PlayerInventory inventory = go.AddComponent<PlayerInventory>();
        int objectId = 7001;
        inventory.ReplaceFromServer(new List<CharacterInventory.Row>
        {
            Row(objectId, DarinsLetterId, "quest")
        }, 1);
        DrainMainThreadDispatcher(dispatcher);

        Assert.True(inventory.UseItem(objectId));
        Assert.AreEqual(1, transport.Commands.Count);
        Assert.IsInstanceOf<UseItemCommand>(transport.Commands[0]);
    }

    [Test]
    public void System_message_148_shows_once_from_server_apply()
    {
        var messages = new SystemMessageTable();
        messages.Initialize();
        TablePacketServices.Bind(systemMessages: messages);

        SystemMsgWindow system = SystemMsgWindow.Ensure();
        _spawned.Add(system.gameObject);
        if (!system.gameObject.activeInHierarchy)
            system.gameObject.SetActive(true);
        RunSystemMsgBuildWindow(system, AttachHudRoot());
        PinSystemMsgSingleton(system);

        var chatGo = new GameObject("chat-2081");
        _spawned.Add(chatGo);
        ChatWindow chat = chatGo.AddComponent<ChatWindow>();

        var apply = new MessagePacketApply(chat, null, new PacketApplyQueue(new InlinePump()), messages, null);
        var dto = new SystemMessageDto();
        SetField(dto, "_smId", 148);
        SetField(dto, "_params", Array.Empty<SMParam>());

        apply.SystemMessage(dto);
        DrainSystemMsgPending(system);

        FieldInfo linesField = typeof(SystemMsgWindow).GetField("_lines", AnyInstance);
        var lines = (List<Label>)linesField.GetValue(system);
        Assert.AreEqual(1, lines.Count);
        StringAssert.Contains("cannot use quest items", lines[0].text.ToLowerInvariant());
    }

    [Test]
    public void Item_count_is_bag_plus_equipped_without_double_count()
    {
        var transport = new RecordingZoneTransport
        {
            PlayerInfo = new PlayerInfoInterlude
            {
                Appearance = new PlayerAppearance { SlotEnchant = new int[NetPaperdoll.Count] }
            }
        };
        ZoneCommands.Bind(transport);

        UnityMainThreadDispatcher dispatcher = BindEditModeDispatcher("dispatcher-2081-count");

        var go = new GameObject("inv-2081-count");
        _spawned.Add(go);
        PlayerInventory inventory = go.AddComponent<PlayerInventory>();
        inventory.ReplaceFromServer(new List<CharacterInventory.Row>
        {
            Row(1, HealingPotionId, "etc"),
            Row(2, HealingPotionId + 1, "etc"),
            Row(3, DarinsLetterId, "quest"),
            Row(4, 112, "weapon", equippedSlot: NetPaperdoll.RightHand),
        }, 1);
        DrainMainThreadDispatcher(dispatcher);
        Assert.AreEqual(4, inventory.UsedSlots);

        inventory.ApplyFromServer(new List<CharacterInventory.Change>
        {
            new CharacterInventory.Change
            {
                Code = CharacterInventory.Modify,
                Row = Row(2, HealingPotionId + 1, "etc", equippedSlot: NetPaperdoll.Gloves)
            }
        }, 2);
        DrainMainThreadDispatcher(dispatcher);
        Assert.AreEqual(4, inventory.UsedSlots);
    }

    [Test]
    public void Unknown_kind_logs_error()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[CategoryFromZone\].*unrecognized Kind=""bogus"""));
        ItemInstance item = NetGearSession.ToItemInstance(Row(99, HealingPotionId, "bogus"), 0);
        Assert.AreEqual(ItemCategory.Item, item.Category);
    }

    [Test]
    public void Quest_tab_rebind_updates_without_reopening()
    {
        InventoryTab quest = NewQuestTab();
        InitTabSlots(quest);
        quest.SetItemList(new List<ItemInstance>());
        Assert.IsTrue(SlotAt(quest, 0).IsEmpty);

        quest.SetItemList(new List<ItemInstance>
        {
            NetGearSession.ToItemInstance(Row(5002, DarinsLetterId, "quest"), 0)
        });
        Assert.AreEqual(DarinsLetterId, SlotAt(quest, 0).ItemId);

        quest.SetItemList(new List<ItemInstance>());
        Assert.IsTrue(SlotAt(quest, 0).IsEmpty);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.IsNotNull(field, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }
}