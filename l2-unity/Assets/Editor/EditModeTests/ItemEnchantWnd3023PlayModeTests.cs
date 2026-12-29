using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Refs #3023: PlayMode paint/regression for ItemEnchantWnd S-grade grid (first open, re-open, post-result).
/// </summary>
public sealed class ItemEnchantWnd3023PlayModeTests
{
    const int BlessedSWeaponScrollId = 6577;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    IPanel _panel;
    PanelSettings _panelSettings;
    GameObject _hostGo;
    GameObject _inventoryGo;
    GameObject _dispatcherGo;
    EnchantWindow _window;
    PlayerInventory _inventory;
    readonly StringBuilder _diagLog = new StringBuilder();

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [TearDown]
    public void TearDown()
    {
        if (_window != null)
            _window.HideWindow();
        if (_hostGo != null)
            Object.DestroyImmediate(_hostGo);
        if (_inventoryGo != null)
            Object.DestroyImmediate(_inventoryGo);
        if (_dispatcherGo != null)
            Object.DestroyImmediate(_dispatcherGo);
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        InventoryPacketServices.Bind(inventory: null);
        IconPacketServices.Bind(icons: null);
        TablePacketServices.Bind(
            items: null,
            armorGrps: null,
            weaponGrps: null,
            etcItemGrps: null,
            itemNames: null,
            sysStrings: null);
    }

    [UnityTest]
    public IEnumerator S_grade_grid_il_cell_0_painted_first_open_second_open_and_post_enchant()
    {
        BuildPlayModeEnchantHarness();
        BootstrapBlessedSWeaponInventory();
        ItemInstance scroll = RequireInventoryItem(7101);

        _window.ShowWindow(scroll);
        yield return null;
        yield return ForcePanelLayoutCoroutine();
        AssertGridPaintPhase("first-open", expectFilled: true);

        VisualElement itemWnd = ItemWndElement();
        itemWnd.Insert(0, new VisualElement { name = "layout-stamp" });
        Assert.IsTrue(InterludeWindowLayout.Apply(_windowEle(), EnchantWindow.LayoutName));
        yield return ForcePanelLayoutCoroutine();
        AssertGridPaintPhase("after-layout-reapply", expectFilled: true);

        _window.HideWindow();
        yield return null;
        _window.ShowWindow(scroll);
        yield return null;
        yield return ForcePanelLayoutCoroutine();
        AssertGridPaintPhase("second-open", expectFilled: true);

        object enchantSlot0 = GetEnchantSlot(0);
        Assert.IsNotNull(GetSlotItem(enchantSlot0));
        MethodInfo selectSlot = typeof(EnchantWindow).GetMethod("SelectSlot", AnyInstance);
        selectSlot.Invoke(_window, new[] { enchantSlot0 });

        EnchantInventoryRevealPolicy.BeginRoll();
        _window.Session.ApplyOutcome(ItemEnchantOutcome.Fail, closeAfterAnim: false);
        MethodInfo animHelper = typeof(EnchantWindow).GetMethod("PlayEnchantAnimationCoroutine", AnyInstance);
        IEnumerator routine = (IEnumerator)animHelper.Invoke(_window, new object[] { false });
        while (routine != null && routine.MoveNext()) { }

        Assert.AreEqual(ItemEnchantPhase.Selecting, _window.Session.Phase, "window stays open after keep result");
        yield return null;
        yield return ForcePanelLayoutCoroutine();
        AssertGridPaintPhase("post-enchant", expectFilled: true);
    }

    void AssertGridPaintPhase(string phase, bool expectFilled)
    {
        VisualElement itemWnd = ItemWndElement();
        VisualElement cell0 = itemWnd.Q<VisualElement>(InterludeItemGrid.CellName(0));
        Assert.IsNotNull(cell0, phase + ": il-cell-0 missing");

        object slot0 = GetEnchantSlot(0);
        VisualElement slotCell = GetSlotElement(slot0);
        Assert.IsTrue(
            ReferenceEquals(cell0, slotCell),
            phase + ": slot must reference live il-cell-0 (stale cell binding)");
        Assert.IsNotNull(cell0.panel, phase + ": il-cell-0 must be mounted on a panel");

        Rect bound = cell0.worldBound;
        Assert.IsFalse(float.IsNaN(bound.width) || float.IsNaN(bound.height), phase + ": worldBound must be valid");
        Assert.Greater(bound.width, 0f, phase + ": il-cell-0 world width must be positive after layout");
        Assert.Greater(bound.height, 0f, phase + ": il-cell-0 world height must be positive after layout");

        Assert.AreNotEqual(DisplayStyle.None, cell0.resolvedStyle.display, phase + ": display must not be None");
        Assert.AreNotEqual(Visibility.Hidden, cell0.resolvedStyle.visibility, phase + ": visibility must not be Hidden");

        LogCellDiagnostics(phase, cell0, itemWnd, slot0);

        if (expectFilled)
        {
            Assert.IsTrue(cell0.ClassListContains("item"), phase + ": il-cell-0 must be a filled item cell");
            StyleBackground bg = cell0.style.backgroundImage;
            Assert.IsTrue(
                bg.value != null && bg.value.texture != null,
                phase + ": il-cell-0 must have a painted item icon. " + _diagLog);
            Assert.Less(cell0.resolvedStyle.opacity, 1.01f, phase + ": opacity sanity");
            Assert.Greater(cell0.resolvedStyle.opacity, 0.01f, phase + ": opacity sanity");
        }
    }

    void LogCellDiagnostics(string phase, VisualElement cell0, VisualElement itemWnd, object slot0)
    {
        _diagLog.Clear();
        _diagLog.Append(phase).Append(" cell0 bound=").Append(cell0.worldBound)
            .Append(" display=").Append(cell0.resolvedStyle.display)
            .Append(" visibility=").Append(cell0.resolvedStyle.visibility)
            .Append(" opacity=").Append(cell0.resolvedStyle.opacity);

        StyleBackground bg = cell0.style.backgroundImage;
        _diagLog.Append(" bgTexture=")
            .Append(bg.value != null && bg.value.texture != null ? bg.value.texture.name : "null");

        VisualElement body = _windowEle().Q(InterludeWindowTitleChrome.BodyName);
        VisualElement overlay = body?.Q(EnchantWindow.AnimOverlayName);
        if (overlay != null)
        {
            StyleBackground overlayBg = overlay.style.backgroundImage;
            string overlayBgName = overlayBg.value.texture != null ? overlayBg.value.texture.name : "none";
            _diagLog.Append(" overlayDisplay=").Append(overlay.resolvedStyle.display)
                .Append(" overlayBound=").Append(overlay.worldBound)
                .Append(" overlayBg=").Append(overlayBgName);
            int itemIndex = body.IndexOf(itemWnd);
            int overlayIndex = body.IndexOf(overlay);
            _diagLog.Append(" zItemWnd=").Append(itemIndex).Append(" zOverlay=").Append(overlayIndex);
        }

        ItemInstance item = GetSlotItem(slot0);
        _diagLog.Append(" slotItem=")
            .Append(item != null ? item.ItemId.ToString() : "null");

        Debug.Log("[ItemEnchantWnd3023PlayMode] " + _diagLog);
    }

    IEnumerator ForcePanelLayoutCoroutine()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
        yield return null;
    }

    void BuildPlayModeEnchantHarness()
    {
        BootstrapItemTables();
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);

        var icons = new IconManager();
        IconPacketServices.Bind(icons: icons);
        icons.Initialize();
        icons.CacheIcons();

        global::System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        Assert.IsNotNull(theme);
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
        _panel.visualTree.style.width = 1280f;
        _panel.visualTree.style.height = 720f;

        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
            "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);

        _dispatcherGo = new GameObject("ItemEnchant3023PlayModeDispatcher");
        var dispatcher = _dispatcherGo.AddComponent<UnityMainThreadDispatcher>();
        DispatcherPacketServices.Bind(dispatcher: dispatcher);

        _inventoryGo = new GameObject("ItemEnchant3023PlayModeInventory");
        _inventory = _inventoryGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: _inventory);

        _hostGo = new GameObject("ItemEnchantWnd3023PlayMode");
        _window = _hostGo.AddComponent<EnchantWindow>();

        MethodInfo loadAssets = typeof(EnchantWindow).GetMethod("LoadAssets", AnyInstance);
        MethodInfo buildWindow = typeof(EnchantWindow).GetMethod("BuildWindow", AnyInstance);
        loadAssets.Invoke(_window, null);
        IEnumerator routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        VisualElement windowEle = _windowEle();
        windowEle.style.position = Position.Absolute;
        windowEle.style.left = 40f;
        windowEle.style.top = 40f;
        if (windowEle.parent != _panel.visualTree)
            _panel.visualTree.Add(windowEle);
    }

    void BootstrapBlessedSWeaponInventory()
    {
        int sWeaponId = FindWeaponItemId(ItemGrade.s);
        Assert.Greater(sWeaponId, 0);
        var rows = new List<CharacterInventory.Row> { MakeRow(7101, BlessedSWeaponScrollId, "etc") };
        for (int i = 0; i < 8; i++)
            rows.Add(MakeRow(7110 + i, sWeaponId, "weapon"));
        _inventory.ReplaceFromServer(rows, 1);
    }

    static CharacterInventory.Row MakeRow(int objectId, int itemId, string kind) =>
        new CharacterInventory.Row
        {
            ObjectId = objectId,
            ItemId = itemId,
            Count = 1,
            EnchantLevel = 0,
            EquippedSlot = -1,
            BodySlot = "rhand",
            Kind = kind,
        };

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

    VisualElement _windowEle() =>
        (VisualElement)typeof(L2Window).GetField("_windowEle", AnyInstance).GetValue(_window);

    VisualElement ItemWndElement()
    {
        VisualElement body = _windowEle().Q(InterludeWindowTitleChrome.BodyName);
        return body.Q("ItemWnd");
    }

    object GetEnchantSlot(int index)
    {
        FieldInfo slotsField = typeof(EnchantWindow).GetField("_slots", AnyInstance);
        var slots = (IList)slotsField.GetValue(_window);
        return slots[index];
    }

    static ItemInstance GetSlotItem(object slot) =>
        (ItemInstance)slot.GetType().GetProperty("Item", AnyInstance).GetValue(slot);

    static VisualElement GetSlotElement(object slot)
    {
        FieldInfo field = slot.GetType().GetField("_slotElement", AnyInstance);
        return (VisualElement)field.GetValue(slot);
    }
}