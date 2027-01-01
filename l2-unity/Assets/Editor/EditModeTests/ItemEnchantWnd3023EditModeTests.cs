using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Refs #3023: ItemEnchantWnd S-grade weapon grid, aCis exclusions, Kind validation, post-result grid refresh.
/// </summary>
public sealed class ItemEnchantWnd3023EditModeTests
{
    const int BlessedSWeaponScrollId = 6577;
    const int BlessedSArmorScrollId = 6578;
    const int DWeaponScrollId = 955;

    static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    UnityMainThreadDispatcher _savedDispatcher;
    SysStringTable _savedSysStrings;
    GameObject _dispatcherGo;
    UnityMainThreadDispatcher _dispatcher;
    GameObject _inventoryGo;
    PlayerInventory _inventory;
    GameObject _hostGo;
    EnchantWindow _window;
    IPanel _panel;
    PanelSettings _panelSettings;

    [SetUp]
    public void SetUp()
    {
        _savedDispatcher = EditModeMainThreadDispatcherHarness.CaptureDispatcherBinding();
        _savedSysStrings = EditModeMainThreadDispatcherHarness.CaptureSysStringsBinding();
        _dispatcherGo = new GameObject("ItemEnchant3023Dispatcher");
        _dispatcher = EditModeMainThreadDispatcherHarness.InstallOn(_dispatcherGo);
        EditModeMainThreadDispatcherHarness.BindInitializedSysStrings();
    }

    [TearDown]
    public void TearDown()
    {
        if (_window != null)
            _window.HideWindow();
        InventoryPacketServices.Bind(inventory: null, window: null);
        TablePacketServices.Bind(
            items: null,
            armorGrps: null,
            weaponGrps: null,
            etcItemGrps: null,
            itemNames: null,
            sysStrings: null);

        EditModeMainThreadDispatcherHarness.RestoreDispatcherBinding(_savedDispatcher);
        EditModeMainThreadDispatcherHarness.RestoreSysStringsBinding(_savedSysStrings);
        EditModeMainThreadDispatcherHarness.ClearUnityMainThreadDispatcherStaticInstance();

        if (_hostGo != null)
            Object.DestroyImmediate(_hostGo);
        if (_inventoryGo != null)
            Object.DestroyImmediate(_inventoryGo);
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        if (_dispatcherGo != null)
            Object.DestroyImmediate(_dispatcherGo);
        _hostGo = null;
        _inventoryGo = null;
        _window = null;
        _panel = null;
        _panelSettings = null;
        _dispatcher = null;
        _dispatcherGo = null;
    }

    [Test]
    public void Blessed_S_weapon_scroll_lists_two_distinct_S_weapons_from_server_rows()
    {
        BootstrapItemTables();
        int sWeaponA = FindWeaponItemId(ItemGrade.s);
        int sWeaponB = FindSecondWeaponItemId(ItemGrade.s, sWeaponA);
        Assert.Greater(sWeaponA, 0);
        Assert.Greater(sWeaponB, 0);

        AssertEligible(
            BlessedSWeaponScrollId,
            ItemGrade.s,
            new[] { 8010, 8011 },
            null,
            MakeRow(8010, sWeaponA, "weapon"),
            MakeRow(8011, sWeaponB, "weapon"));
    }

    [Test]
    public void S_armor_scroll_lists_S_armor_not_weapons()
    {
        BootstrapItemTables();
        AssertEligible(
            BlessedSArmorScrollId,
            ItemGrade.s,
            new[] { 8020 },
            new[] { 8021 },
            MakeRow(8020, FindArmorItemId(ItemGrade.s), "armor"),
            MakeRow(8021, FindWeaponItemId(ItemGrade.s), "weapon"));
    }

    [Test]
    public void Empty_or_bad_Kind_logs_error_and_is_not_listed()
    {
        BootstrapItemTables();
        int sWeapon = FindWeaponItemId(ItemGrade.s);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[CategoryFromZone\\].*8010.*missing Kind"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[CategoryFromZone\\].*8011.*unrecognized Kind"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[ItemEnchantWnd\\].*invalid Kind.*8010"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[ItemEnchantWnd\\].*invalid Kind.*8011"));
        AssertEligible(
            BlessedSWeaponScrollId,
            ItemGrade.s,
            System.Array.Empty<int>(),
            new[] { 8010, 8011 },
            MakeRow(8010, sWeapon, ""),
            MakeRow(8011, sWeapon, "not_a_kind"));
    }

    [Test]
    public void Exclusion_hero_weapon_6611_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(6611, "weapon", BlessedSWeaponScrollId);
    }

    [Test]
    public void Exclusion_hero_circlet_6842_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(ItemEnchantEligibility.HeroCircletItemId, "armor", BlessedSArmorScrollId);
    }

    [Test]
    public void Exclusion_shadow_weapon_8821_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(8821, "weapon", BlessedSWeaponScrollId);
    }

    [Test]
    public void Exclusion_fishing_rod_6529_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(6529, "weapon", BlessedSWeaponScrollId);
    }

    [Test]
    public void Exclusion_traveler_weapon_7816_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(7816, "weapon", BlessedSWeaponScrollId);
    }

    [Test]
    public void Exclusion_etc_item_is_not_listed()
    {
        BootstrapItemTables();
        AssertExcludedFromGrid(DWeaponScrollId, "etc", BlessedSWeaponScrollId);
    }

    [Test]
    public void Live_enchant_grid_stays_populated_after_zone_result_animation()
    {
        BootstrapItemTables();
        BuildLiveEnchantWindow();
        BootstrapInventoryForBlessedS(out int scrollOid, out int weaponOid);

        ItemInstance scroll = RequireInventoryItem(scrollOid);
        _window.ShowWindow(scroll);
        AssertEnchantGridDisplayFilled("grid must show eligible items after ShowWindow");

        _window.ApplyZoneResult(new NetEnchantResult
        {
            Result = NetEnchant.ResultKeep,
            ObjectId = weaponOid,
            EnchantLevel = 1
        });

        MethodInfo animHelper = typeof(EnchantWindow).GetMethod("PlayEnchantAnimationCoroutine", AnyInstance);
        IEnumerator routine = (IEnumerator)animHelper.Invoke(_window, new object[] { false });
        while (routine != null && routine.MoveNext()) { }

        Assert.AreEqual(ItemEnchantPhase.Selecting, _window.Session.Phase);
        AssertEnchantGridDisplayFilled("grid must stay filled after server reply");
    }

    void AssertExcludedFromGrid(int itemId, string kind, int scrollItemId)
    {
        AssertEligible(scrollItemId, ItemGrade.s, System.Array.Empty<int>(), new[] { 9000 },
            MakeRow(9000, itemId, kind));
    }

    void AssertEligible(
        int scrollItemId,
        ItemGrade scrollGrade,
        int[] expectAccepted,
        int[] expectRejected,
        params CharacterInventory.Row[] itemRows)
    {
        var rows = new List<CharacterInventory.Row> { MakeRow(7001, scrollItemId, "etc") };
        for (int i = 0; i < itemRows.Length; i++)
            rows.Add(itemRows[i]);

        _inventoryGo = new GameObject("ItemEnchant3023Inventory");
        _inventory = _inventoryGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: _inventory);
        _inventory.ReplaceFromServer(rows, 1);
        EditModeMainThreadDispatcherHarness.Drain(_dispatcher);
        AssertBagViewMatchesServerRows(rows);

        ItemInstance scroll = RequireInventoryItem(7001);
        EtcItem etc = scroll.ItemData as EtcItem;
        Assert.IsNotNull(etc);
        string scrollEtc = etc.EtcItemgrp.EtcItemType;
        ItemGrade resolvedGrade = ItemEnchantSessionState.ResolveEnchantScrollGrade(
            scroll.ItemId, scroll.GetItemGrade(), etc.EtcItemgrp.Icon);
        Assert.AreEqual(scrollGrade, resolvedGrade);

        if (expectAccepted != null)
        {
            for (int i = 0; i < expectAccepted.Length; i++)
            {
                int oid = expectAccepted[i];
                ItemInstance item = RequireInventoryItem(oid);
                Assert.IsTrue(_inventory.Book.TryGet(oid, out CharacterInventory.Row row));
                Assert.IsTrue(ItemEnchantEligibility.TryAcceptForEnchantGrid(
                    row, item, scrollEtc, resolvedGrade, scroll.ObjectId,
                    out ItemEnchantEligibility.GridRejection rejection,
                    out _), "objectId " + oid + " should be eligible but was " + rejection);
            }
        }

        if (expectRejected != null)
        {
            for (int i = 0; i < expectRejected.Length; i++)
            {
                int oid = expectRejected[i];
                ItemInstance item = RequireInventoryItem(oid);
                Assert.IsTrue(_inventory.Book.TryGet(oid, out CharacterInventory.Row row));
                Assert.IsFalse(ItemEnchantEligibility.TryAcceptForEnchantGrid(
                    row, item, scrollEtc, resolvedGrade, scroll.ObjectId,
                    out _, out _));
            }
        }
    }

    void BootstrapInventoryForBlessedS(out int scrollOid, out int weaponOid)
    {
        scrollOid = 7101;
        weaponOid = 7110;
        var rows = new List<CharacterInventory.Row>
        {
            MakeRow(scrollOid, BlessedSWeaponScrollId, "etc"),
            MakeRow(weaponOid, FindWeaponItemId(ItemGrade.s), "weapon"),
        };
        _inventory.ReplaceFromServer(rows, 1);
        EditModeMainThreadDispatcherHarness.Drain(_dispatcher);
        AssertBagViewMatchesServerRows(rows);
    }

    static CharacterInventory.Row MakeRow(int objectId, int itemId, string kind) =>
        new CharacterInventory.Row
        {
            ObjectId = objectId,
            ItemId = itemId,
            Count = 1,
            EnchantLevel = 0,
            EquippedSlot = -1,
            BodySlot = itemId >= 6529 && itemId <= 6534 ? "lrhand" : "rhand",
            Kind = kind,
        };

    void BootstrapItemTables()
    {
        Assert.IsNotNull(_dispatcher, "SetUp must install EditMode main-thread dispatcher before inventory publish");
        Assert.IsTrue(DispatcherPacketServices.Exists, "DispatcherPacketServices must be bound before ReplaceFromServer");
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

    void AssertBagViewMatchesServerRows(IReadOnlyList<CharacterInventory.Row> rows)
    {
        Dictionary<int, ItemInstance> bag = _inventory.GetPlayerInventory();
        Assert.AreEqual(rows.Count, bag.Count, "inventory bag view must update after dispatcher drain");
        for (int i = 0; i < rows.Count; i++)
        {
            int objectId = rows[i].ObjectId;
            Assert.IsTrue(bag.ContainsKey(objectId), "bag view missing objectId " + objectId);
        }
    }

    void AssertEnchantGridDisplayFilled(string because)
    {
        VisualElement itemWnd = ItemWndElement();
        int filled = CountFilledItemCells(itemWnd);
        Assert.Greater(filled, 0, because);
    }

    void AssertOkButtonShowsTableSysString()
    {
        string expected = TablePacketServices.SysStrings.Get(InterludeButtonLabel.SysStringOk);
        Assert.IsFalse(string.IsNullOrEmpty(expected), "sysstring " + InterludeButtonLabel.SysStringOk + " must resolve from "
            + InterludeButtonLabel.TablePath);
        Assert.That(expected, Does.Not.StartWith("[text ").And.Not.EndWith("]"),
            "sysstring " + InterludeButtonLabel.SysStringOk + " must be loaded from " + InterludeButtonLabel.TablePath);
        VisualElement root = (VisualElement)typeof(L2Window).GetField("_windowEle", AnyInstance).GetValue(_window);
        Button okButton = root.Q<Button>(EnchantWindow.OkButtonName);
        Assert.IsNotNull(okButton, "btnOK");
        Label label = okButton.Q<Label>("ButtonLabel");
        Assert.IsNotNull(label, "btnOK ButtonLabel");
        Assert.AreEqual(expected, label.text, "btnOK face must paint sysstring from table");
    }

    static int FindWeaponItemId(ItemGrade grade)
    {
        for (int id = 1; id < 30000; id++)
        {
            AbstractItem item = TablePacketServices.Items.GetItem(id);
            if (item is Weapon && item.Itemgrp.Grade == grade)
                return id;
        }
        return 0;
    }

    static int FindSecondWeaponItemId(ItemGrade grade, int skipId)
    {
        for (int id = 1; id < 30000; id++)
        {
            if (id == skipId)
                continue;
            AbstractItem item = TablePacketServices.Items.GetItem(id);
            if (item is Weapon && item.Itemgrp.Grade == grade)
                return id;
        }
        return 0;
    }

    static int FindArmorItemId(ItemGrade grade)
    {
        for (int id = 1; id < 30000; id++)
        {
            AbstractItem item = TablePacketServices.Items.GetItem(id);
            if (item is Armor && item.Itemgrp.Grade == grade)
                return id;
        }
        return 0;
    }

    ItemInstance RequireInventoryItem(int objectId)
    {
        foreach (KeyValuePair<int, ItemInstance> pair in _inventory.GetPlayerInventory())
        {
            if (pair.Value != null && pair.Value.ObjectId == objectId)
                return pair.Value;
        }
        Assert.Fail("inventory missing objectId " + objectId);
        return null;
    }

    void BuildLiveEnchantWindow()
    {
        _inventoryGo = new GameObject("ItemEnchant3023InventoryLive");
        _inventory = _inventoryGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: _inventory);

        global::System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme.tss missing");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1280f;
        _panel.visualTree.style.height = 720f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
            "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _hostGo = new GameObject("ItemEnchantWnd3023");
        _window = _hostGo.AddComponent<EnchantWindow>();
        MethodInfo loadAssets = typeof(EnchantWindow).GetMethod("LoadAssets", AnyInstance);
        MethodInfo buildWindow = typeof(EnchantWindow).GetMethod("BuildWindow", AnyInstance);
        loadAssets.Invoke(_window, null);
        IEnumerator routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        VisualElement windowEle = (VisualElement)typeof(L2Window)
            .GetField("_windowEle", AnyInstance).GetValue(_window);
        if (windowEle.parent != _panel.visualTree)
            _panel.visualTree.Add(windowEle);

        AssertOkButtonShowsTableSysString();
    }

    VisualElement ItemWndElement()
    {
        VisualElement root = (VisualElement)typeof(L2Window).GetField("_windowEle", AnyInstance).GetValue(_window);
        VisualElement body = root.Q(InterludeWindowTitleChrome.BodyName);
        return body.Q("ItemWnd");
    }

    static int CountFilledItemCells(VisualElement itemWnd)
    {
        int filled = 0;
        for (int i = 0; ; i++)
        {
            VisualElement cell = itemWnd.Q(InterludeItemGrid.CellName(i));
            if (cell == null)
                break;
            if (cell.ClassListContains("item"))
                filled++;
        }
        return filled;
    }
}