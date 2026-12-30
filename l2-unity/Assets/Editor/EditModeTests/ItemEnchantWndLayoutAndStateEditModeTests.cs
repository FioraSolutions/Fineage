using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2634: Interlude ItemEnchantWnd layout (256x401, itemenchant_back, title chrome, txtTitle,
/// ItemWnd 6x9 grid, btnOK/btnCancel), session state machine, scroll eligibility, and audio/anim assets.
/// </summary>
public sealed class ItemEnchantWndLayoutAndStateEditModeTests
{
    const int DWeaponScrollItemId = 955;
    const int DArmorScrollItemId = 956;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    IPanel _panel;
    PanelSettings _panelSettings;
    GameObject _hostGo;
    GameObject _inventoryGo;
    EnchantWindow _window;
    PlayerInventory _inventory;
    SysStringTable _prevSysStrings;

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
            UnityEngine.Object.DestroyImmediate(_hostGo);
        if (_inventoryGo != null)
            UnityEngine.Object.DestroyImmediate(_inventoryGo);
        _hostGo = null;
        _inventoryGo = null;
        _window = null;
        _inventory = null;

        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as IDisposable)?.Dispose();
            _panel = null;
        }

        if (_panelSettings != null)
        {
            UnityEngine.Object.DestroyImmediate(_panelSettings);
            _panelSettings = null;
        }

        ItemEnchantPacketServices.Bind(enchant: null);
        InventoryPacketServices.Bind(inventory: null, window: null);
        TablePacketServices.Bind(
            items: null,
            armorGrps: null,
            weaponGrps: null,
            etcItemGrps: null,
            itemNames: null,
            sysStrings: _prevSysStrings);
    }

    [Test]
    public void ItemEnchantWnd_resolves_interlude_256x401_layout_with_chrome_grid_and_buttons()
    {
        bool ok = InterludeWindowLayout.TryWindowSize("ItemEnchantWnd", out float width, out float height);
        Assert.IsTrue(ok, "ItemEnchantWnd is missing from WindowLayouts.json");
        Assert.AreEqual(256f, width);
        Assert.AreEqual(401f, height);

        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "ItemEnchantWnd"));

        // Title chrome (20px FrameBack bar + close button + drag-area)
        VisualElement titleBar = host.Q(InterludeWindowTitleChrome.TitleBarName);
        Assert.IsNotNull(titleBar, "ItemEnchantWnd must have InterludeTitleBar");
        Assert.IsNotNull(titleBar.Q<Label>(InterludeWindowTitleChrome.TitleLabelName), "title label");
        Assert.IsNotNull(titleBar.Q(InterludeWindowTitleChrome.CloseButtonName), "close button");

        // Body holds itemenchant_back offset by 20px below the title bar so the 6x9 grid aligns with ItemWnd
        VisualElement body = host.Q(InterludeWindowTitleChrome.BodyName);
        Assert.IsNotNull(body, "InterludeWindowBody");
        Assert.AreEqual(
            InterludeWindowTitleChrome.TitleBarHeight,
            body.style.backgroundPositionY.value.offset.value,
            0.01f,
            "itemenchant_back must sit at y=20 below the title bar");

        // txtTitle at (11, 32)
        Label txtTitle = body.Q<Label>("txtTitle");
        Assert.IsNotNull(txtTitle, "txtTitle");
        Assert.AreEqual(11f, txtTitle.style.left.value.value, 0.01f);
        Assert.AreEqual(32f, txtTitle.style.top.value.value, 0.01f);
        Assert.AreEqual(StyleKeyword.Auto, txtTitle.style.height.keyword, "txtTitle is autosize height 0 in xdat");
        Assert.AreEqual(9f, txtTitle.style.fontSize.value.value, 0.01f, "autosize title uses Tahoma 9");

        // ItemWnd at (9, 48), 240x318, 6x9 = 54 cells (32x32, gapX=5, gapY=3)
        VisualElement itemWnd = body.Q("ItemWnd");
        Assert.IsNotNull(itemWnd, "ItemWnd");
        Assert.AreEqual(9f, itemWnd.style.left.value.value, 0.01f);
        Assert.AreEqual(48f, itemWnd.style.top.value.value, 0.01f);
        Assert.AreEqual(240f, itemWnd.style.width.value.value, 0.01f);
        Assert.AreEqual(318f, itemWnd.style.height.value.value, 0.01f);
        Assert.AreEqual(54, itemWnd.childCount, "ItemWnd must stamp 6x9 = 54 cells");

        VisualElement cell0 = itemWnd.Q(InterludeItemGrid.CellName(0));
        VisualElement cell1 = itemWnd.Q(InterludeItemGrid.CellName(1));
        VisualElement cell6 = itemWnd.Q(InterludeItemGrid.CellName(6));
        Assert.IsNotNull(cell0);
        Assert.AreEqual(0f, cell0.style.left.value.value, 0.01f);
        Assert.AreEqual(0f, cell0.style.top.value.value, 0.01f);
        Assert.AreEqual(32f, cell0.style.width.value.value, 0.01f);
        Assert.AreEqual(32f, cell0.style.height.value.value, 0.01f);
        Assert.AreEqual(37f, cell1.style.left.value.value, 0.01f, "col pitch = 32 + gapX(5)");
        Assert.AreEqual(35f, cell6.style.top.value.value, 0.01f, "row pitch = 32 + gapY(3)");

        // btnOK (51, 372, 76x23) and btnCancel (131, 372, 76x23) fully inside 401px frame
        Button btnOk = body.Q<Button>("btnOK");
        Button btnCancel = body.Q<Button>("btnCancel");
        Assert.IsNotNull(btnOk, "btnOK");
        Assert.IsNotNull(btnCancel, "btnCancel");
        Assert.AreEqual(51f, btnOk.style.left.value.value, 0.01f);
        Assert.AreEqual(372f, btnOk.style.top.value.value, 0.01f);
        Assert.AreEqual(76f, btnOk.style.width.value.value, 0.01f);
        Assert.AreEqual(23f, btnOk.style.height.value.value, 0.01f);
        Assert.AreEqual(131f, btnCancel.style.left.value.value, 0.01f);
        Assert.AreEqual(372f, btnCancel.style.top.value.value, 0.01f);
        Assert.LessOrEqual(btnOk.style.top.value.value + btnOk.style.height.value.value, height, "btnOK must not clip");
        Assert.LessOrEqual(btnCancel.style.top.value.value + btnCancel.style.height.value.value, height, "btnCancel must not clip");
    }

    [Test]
    public void SessionState_transitions_cleanly_and_blocks_double_confirm_and_self_select()
    {
        var state = new ItemEnchantSessionState();
        Assert.AreEqual(ItemEnchantPhase.Closed, state.Phase);
        Assert.IsFalse(state.TryBeginRoll(out _));

        state.Open(100, "Scroll: Enchant Weapon (D)");
        Assert.AreEqual(ItemEnchantPhase.Selecting, state.Phase);
        Assert.IsTrue(state.CanSelect);

        // Cannot select scroll itself or invalid id
        Assert.IsFalse(state.Select(0, 100));
        Assert.IsFalse(state.Select(0, 0));
        Assert.IsFalse(state.TryBeginRoll(out _));

        // Select valid target
        Assert.IsTrue(state.Select(2, 200));
        Assert.AreEqual(2, state.SelectedIndex);
        Assert.AreEqual(200, state.SelectedObjectId);

        // Confirm starts roll and blocks second confirm
        Assert.IsTrue(state.TryBeginRoll(out int targetId));
        Assert.AreEqual(200, targetId);
        Assert.AreEqual(ItemEnchantPhase.Rolling, state.Phase);
        Assert.IsTrue(state.IsAnimatingOrRolling);
        Assert.IsFalse(state.TryBeginRoll(out _));
        Assert.IsFalse(state.Select(3, 300));

        // Outcome transitions to ResultSuccess and closes on CompleteAnimation
        Assert.AreEqual(ItemEnchantPhase.ResultSuccess, state.ApplyOutcome(ItemEnchantOutcome.Success, true));
        Assert.IsTrue(state.PendingCloseFromServer);
        state.CompleteAnimation();
        Assert.AreEqual(ItemEnchantPhase.Closed, state.Phase);
        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void Scroll_eligibility_matches_interlude_weapon_armor_and_grade_rules()
    {
        Assert.IsTrue(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_wp", ItemGrade.c, ItemCategory.Weapon, ItemGrade.c, 10, 20));
        Assert.IsFalse(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_wp", ItemGrade.c, ItemCategory.Weapon, ItemGrade.d, 10, 20));
        Assert.IsFalse(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_wp", ItemGrade.c, ItemCategory.ShieldArmor, ItemGrade.c, 10, 20));
        Assert.IsFalse(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_wp", ItemGrade.c, ItemCategory.Weapon, ItemGrade.c, 10, 10));

        Assert.IsTrue(ItemEnchantSessionState.IsScrollEligibleForItem(
            "blessed_scrl_enchant_am", ItemGrade.b, ItemCategory.ShieldArmor, ItemGrade.b, 10, 21));
        Assert.IsTrue(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_am", ItemGrade.a, ItemCategory.Jewel, ItemGrade.a, 10, 22));
        Assert.IsFalse(ItemEnchantSessionState.IsScrollEligibleForItem(
            "scrl_enchant_am", ItemGrade.a, ItemCategory.Weapon, ItemGrade.a, 10, 23));
    }

    [Test]
    public void Interlude_enchant_result_sounds_resolve_in_official_wave_table_and_resources()
    {
        string successToken = ItemEnchantSessionState.SoundTokenForResult(true);
        string failToken = ItemEnchantSessionState.SoundTokenForResult(false);
        Assert.AreEqual("ItemSound3.sys_enchant_success", successToken);
        Assert.AreEqual("ItemSound3.sys_enchant_failed", failToken);

        Assert.IsTrue(OfficialWaveTable.TryResolveDatToken(successToken, out string successPath, out string err1), err1);
        Assert.IsTrue(OfficialWaveTable.TryResolveDatToken(failToken, out string failPath, out string err2), err2);
        Assert.IsNotNull(Resources.Load<AudioClip>(successPath), "Missing AudioClip: " + successPath);
        Assert.IsNotNull(Resources.Load<AudioClip>(failPath), "Missing AudioClip: " + failPath);
    }

    [Test]
    public void Interlude_formatting_crystal_grades_and_animation_frame_lists_are_valid()
    {
        Assert.AreEqual("Item Enchant(Scroll: Enchant Weapon (C))",
            ItemEnchantSessionState.FormatWindowTitle("Item Enchant", "Scroll: Enchant Weapon (C)"));
        Assert.AreEqual("Success! The Item is now +4", ItemEnchantSessionState.FormatSuccessMessage(4));
        Assert.AreEqual("Failed! You have obtained 120 crystal(s).", ItemEnchantSessionState.FormatFailMessage(120));
        Assert.AreEqual("Failed!", ItemEnchantSessionState.FormatFailMessage(0));

        Assert.AreEqual(1458, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.d));
        Assert.AreEqual(1459, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.c));
        Assert.AreEqual(1460, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.b));
        Assert.AreEqual(1461, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.a));
        Assert.AreEqual(1462, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.s));
        Assert.AreEqual(0, ItemEnchantSessionState.CrystalItemIdForGrade(ItemGrade.none));

        List<string> loading = EnchantListTextures.GetNameTexturesLoading();
        List<string> success = EnchantListTextures.GetNameTexturesSuccess();
        List<string> fail = EnchantListTextures.GetNameTexturesFail();
        Assert.Greater(loading.Count, 0);
        Assert.Greater(success.Count, 0);
        Assert.Greater(fail.Count, 0);
    }

    [Test]
    public void Runtime_title_set_before_title_bar_survives_first_layout_apply()
    {
        const string runtimeTitle = "Item Enchant(Scroll: Enchant Weapon (D))";
        VisualElement host = new VisualElement();
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(host, runtimeTitle);
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "ItemEnchantWnd"));
        Label chromeTitle = host.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        Assert.IsNotNull(chromeTitle);
        Assert.AreEqual(runtimeTitle, chromeTitle.text);
    }

    [Test]
    public void InterludeItemGrid_second_build_preserves_populated_cells()
    {
        var itemWndControl = new InterludeLayoutControl
        {
            name = "ItemWnd",
            type = "ItemWindow",
            col = 6,
            row = 9,
            iconWidth = 32,
            iconHeight = 32,
            gapX = 5,
            gapY = 3,
            width = 240,
            height = 318,
        };
        var host = new VisualElement();
        InterludeItemGrid.Build(host, itemWndControl);
        Assert.Greater(host.childCount, 0);
        host[0].AddToClassList("item");
        InterludeItemGrid.Build(host, itemWndControl);
        Assert.IsTrue(host[0].ClassListContains("item"), "second Build must not clear populated cells");
    }

    [Test]
    public void InterludeItemGrid_second_build_preserves_cells_when_decorator_prepended()
    {
        var itemWndControl = new InterludeLayoutControl
        {
            name = "ItemWnd",
            type = "ItemWindow",
            col = 6,
            row = 9,
            iconWidth = 32,
            iconHeight = 32,
            gapX = 5,
            gapY = 3,
            width = 240,
            height = 318,
        };
        var host = new VisualElement();
        InterludeItemGrid.Build(host, itemWndControl);
        VisualElement cell0 = host.Q(InterludeItemGrid.CellName(0));
        Assert.IsNotNull(cell0);
        cell0.AddToClassList("item");
        host.Insert(0, new VisualElement { name = "layout-stamp" });
        InterludeItemGrid.Build(host, itemWndControl);
        Assert.IsTrue(
            cell0.ClassListContains("item"),
            "second Build must not clear cells when a non-grid child is prepended to ItemWnd");
    }

    [Test]
    public void Enchant_scroll_item_ids_resolve_expected_grades_from_client_tables()
    {
        BootstrapItemTables();
        AssertScrollGradeFromTables(DWeaponScrollItemId, ItemGrade.d);
        AssertScrollGradeFromTables(DArmorScrollItemId, ItemGrade.d);
        AssertScrollGradeFromTables(729, ItemGrade.a);
        AssertScrollGradeFromTables(730, ItemGrade.a);
        AssertScrollGradeFromTables(947, ItemGrade.b);
        AssertScrollGradeFromTables(948, ItemGrade.b);
        AssertScrollGradeFromTables(951, ItemGrade.c);
        AssertScrollGradeFromTables(952, ItemGrade.c);
        AssertScrollGradeFromTables(959, ItemGrade.s);
        AssertScrollGradeFromTables(960, ItemGrade.s);

        // Crystal scrolls share icon suffix _i01 in etcitemgrp — grade must come from itemId table.
        AssertScrollGradeFromTables(731, ItemGrade.a);
        AssertScrollGradeFromTables(732, ItemGrade.a);
        AssertScrollGradeFromTables(949, ItemGrade.b);
        AssertScrollGradeFromTables(950, ItemGrade.b);
        AssertScrollGradeFromTables(953, ItemGrade.c);
        AssertScrollGradeFromTables(954, ItemGrade.c);
        AssertScrollGradeFromTables(957, ItemGrade.d);
        AssertScrollGradeFromTables(958, ItemGrade.d);
        AssertScrollGradeFromTables(961, ItemGrade.s);
        AssertScrollGradeFromTables(962, ItemGrade.s);

        // Blessed scrolls (6569–6578): per-grade icon suffixes; itemId table is authoritative.
        for (int id = 6569; id <= 6578; id++)
        {
            ItemGrade expected = id switch
            {
                6569 or 6570 => ItemGrade.a,
                6571 or 6572 => ItemGrade.b,
                6573 or 6574 => ItemGrade.c,
                6575 or 6576 => ItemGrade.d,
                6577 or 6578 => ItemGrade.s,
                _ => ItemGrade.none,
            };
            AssertScrollGradeFromTables(id, expected);
        }
    }

    [Test]
    public void TextBox_autosize_overflow_matches_interlude_clip_rules()
    {
        const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic;
        MethodInfo applyRect = typeof(InterludeWindowLayout).GetMethod("ApplyRect", staticFlags);
        Assert.IsNotNull(applyRect, "ApplyRect reflection failed");

        var sizeType = typeof(InterludeLayoutGeometry.Size);
        object MakeSize(float w, float h)
        {
            object s = Activator.CreateInstance(sizeType);
            sizeType.GetField("Left").SetValue(s, 0f);
            sizeType.GetField("Top").SetValue(s, 0f);
            sizeType.GetField("HasWidth").SetValue(s, true);
            sizeType.GetField("HasHeight").SetValue(s, true);
            sizeType.GetField("Width").SetValue(s, w);
            sizeType.GetField("Height").SetValue(s, h);
            return s;
        }

        void AssertOverflow(int autosize, float width, float height, Overflow expected)
        {
            var control = new InterludeLayoutControl
            {
                name = "autosizeProbe",
                type = "TextBox",
                autosize = autosize,
                width = width,
                height = height,
            };
            var element = new Label();
            applyRect.Invoke(null, new object[] { "TestWnd", control, element, MakeSize(width, height) });
            Assert.AreEqual(expected, element.style.overflow.value,
                "autosize=" + autosize + " box " + width + "x" + height);
        }

        AssertOverflow(1, 80f, 14f, Overflow.Visible);
        AssertOverflow(-1, 80f, 14f, Overflow.Hidden);
    }

    [Test]
    public void Live_enchant_window_operations_ignore_destroyed_audio_manager_singleton()
    {
        AudioManager prevAudio = AudioPacketServices.Audio;
        try
        {
            AudioManager[] existing = UnityEngine.Object.FindObjectsByType<AudioManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null)
                    UnityEngine.Object.DestroyImmediate(existing[i].gameObject);
            }

            GameObject audioGo = new GameObject("ItemEnchantAudioRegression");
            AudioManager manager = audioGo.AddComponent<AudioManager>();
            // EditMode does not run Awake unless [ExecuteAlways]; bind explicitly like runtime WirePacketServices.
            AudioPacketServices.Bind(audio: manager);
            Assert.AreSame(manager, AudioPacketServices.Audio);
            UnityEngine.Object.DestroyImmediate(audioGo);
            Assert.IsNull(AudioPacketServices.Audio, "destroyed AudioManager must not resolve from packet services");

            BuildLiveEnchantWindow();
            BootstrapEnchantInventory(out int weaponScrollOid, out int weaponOid, out int armorScrollOid, out int armorOid);
            ItemInstance weaponScroll = RequireInventoryItem(weaponScrollOid);
            ItemInstance armorScroll = RequireInventoryItem(armorScrollOid);

            Assert.DoesNotThrow(() =>
            {
                _window.ShowWindow(weaponScroll);
                _window.HideWindow();
                _window.ShowWindow(armorScroll);
                _window.HideWindow();
            });
        }
        finally
        {
            if (prevAudio != null)
                AudioPacketServices.Bind(audio: prevAudio);
        }
    }

    [Test]
    public void Live_enchant_window_txtTitle_autosize_and_geometry_pass()
    {
        BuildLiveEnchantWindow();
        string runtimeTitle = ItemEnchantSessionState.FormatWindowTitle("Item Enchant", "Scroll: Enchant Weapon (D)");
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle(), runtimeTitle);
        ForceLayout(out float titleHeight);

        VisualElement body = _windowEle().Q(InterludeWindowTitleChrome.BodyName);
        Label txtTitle = body.Q<Label>("txtTitle");
        VisualElement itemWnd = body.Q("ItemWnd");
        Assert.IsNotNull(txtTitle);
        Assert.IsNotNull(itemWnd);
        Assert.IsFalse(float.IsNaN(titleHeight));
        Assert.Greater(titleHeight, 0f, "txtTitle must resolve a positive height after layout");

        Assert.Less(
            TitleBottomPx(txtTitle),
            ItemWndTopPx(itemWnd),
            "txtTitle bottom must sit above ItemWnd (y=48)");
        Assert.AreEqual(runtimeTitle, _windowEle().Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text);

        _windowEle().style.width = 280f;
        ForceLayout(out _);
        Assert.Less(TitleBottomPx(txtTitle), ItemWndTopPx(itemWnd), "txtTitle must stay above ItemWnd after resize");
        Assert.AreEqual(runtimeTitle, _windowEle().Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text);
    }

    [Test]
    public void Live_enchant_populated_grid_survives_geometry_changed_event()
    {
        BuildLiveEnchantWindow();
        BootstrapEnchantInventory(out int scrollOid, out int weaponOid, out _, out _);
        ItemInstance scroll = RequireInventoryItem(scrollOid);
        _window.ShowWindow(scroll);

        VisualElement itemWnd = ItemWndElement();
        VisualElement cell0 = itemWnd.Q(InterludeItemGrid.CellName(0));
        Assert.IsNotNull(cell0);
        Assert.IsTrue(cell0.ClassListContains("item"), "first eligible weapon must be visible in cell 0");
        object slot0 = GetEnchantSlot(0);
        VisualElement slotCellBefore = GetSlotElement(slot0);
        Assert.AreSame(cell0, slotCellBefore);

        int filled = CountFilledItemCells(itemWnd);
        Assert.Greater(filled, 0);

        _windowEle().style.height = 420f;
        ForceLayout(out _);

        Assert.IsTrue(cell0.ClassListContains("item"), "cell 0 must keep its item after GeometryChanged layout");
        Assert.AreSame(cell0, GetSlotElement(GetEnchantSlot(0)), "_slots must still reference the live cell");
        Assert.AreEqual(filled, CountFilledItemCells(itemWnd), "filled cell count must be unchanged after resize");
    }

    [Test]
    public void Live_enchant_scroll_switch_replaces_title_and_grid_contents()
    {
        BuildLiveEnchantWindow();
        BootstrapEnchantInventory(out int weaponScrollOid, out int weaponOid, out int armorScrollOid, out int armorOid);

        ItemInstance weaponScroll = RequireInventoryItem(weaponScrollOid);
        ItemInstance armorScroll = RequireInventoryItem(armorScrollOid);
        _window.ShowWindow(weaponScroll);
        string weaponTitle = _windowEle().Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text;
        ItemInstance firstGridItem = GetSlotItem(GetEnchantSlot(0));
        Assert.IsNotNull(firstGridItem);
        Assert.AreEqual(weaponOid, firstGridItem.ObjectId);

        _window.HideWindow();
        _window.ShowWindow(armorScroll);
        string armorTitle = _windowEle().Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text;
        Assert.AreNotEqual(weaponTitle, armorTitle);
        string sysTitle = TablePacketServices.SysStrings.GetInterlude(ItemEnchantSessionState.SysStringTitle);
        Assert.AreEqual(
            ItemEnchantSessionState.FormatWindowTitle(sysTitle, armorScroll.GetName()),
            armorTitle);

        ItemInstance armorGridItem = GetSlotItem(GetEnchantSlot(0));
        Assert.IsNotNull(armorGridItem);
        Assert.AreEqual(armorOid, armorGridItem.ObjectId);
        Assert.AreNotEqual(weaponOid, armorGridItem.ObjectId);
    }

    [Test]
    public void Live_enchant_eligible_item_filter_respects_scroll_kind_and_grade()
    {
        BuildLiveEnchantWindow();
        BootstrapEnchantInventory(out int weaponScrollOid, out int weaponOid, out _, out int wrongGradeWeaponOid);
        ItemInstance scroll = RequireInventoryItem(weaponScrollOid);
        _window.ShowWindow(scroll);

        HashSet<int> visibleObjectIds = CollectVisibleEnchantItemObjectIds();
        Assert.IsTrue(visibleObjectIds.Contains(weaponOid), "D-grade weapon scroll must list matching D weapon");
        Assert.IsFalse(visibleObjectIds.Contains(weaponScrollOid), "scroll itself must be excluded");
        Assert.IsFalse(visibleObjectIds.Contains(wrongGradeWeaponOid), "wrong-grade weapon must be rejected");
    }

    static float TitleBottomPx(VisualElement txtTitle) =>
        txtTitle.resolvedStyle.top + txtTitle.resolvedStyle.height;

    static float ItemWndTopPx(VisualElement itemWnd) => itemWnd.resolvedStyle.top;

    VisualElement _windowEle() =>
        (VisualElement)typeof(L2Window).GetField("_windowEle", AnyInstance).GetValue(_window);

    VisualElement ItemWndElement()
    {
        VisualElement body = _windowEle().Q(InterludeWindowTitleChrome.BodyName);
        return body.Q("ItemWnd");
    }

    void BuildLiveEnchantWindow()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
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

        BootstrapItemTables();
        _prevSysStrings = TablePacketServices.SysStrings;
        var sysStrings = new SysStringTable();
        sysStrings.Initialize();
        TablePacketServices.Bind(sysStrings: sysStrings);

        _inventoryGo = new GameObject("ItemEnchantInventoryTest");
        _inventory = _inventoryGo.AddComponent<PlayerInventory>();
        InventoryPacketServices.Bind(inventory: _inventory);

        _hostGo = new GameObject("ItemEnchantWnd2708");
        _window = _hostGo.AddComponent<EnchantWindow>();

        MethodInfo loadAssets = typeof(EnchantWindow).GetMethod("LoadAssets", AnyInstance);
        MethodInfo buildWindow = typeof(EnchantWindow).GetMethod("BuildWindow", AnyInstance);
        loadAssets.Invoke(_window, null);
        IEnumerator routine = (IEnumerator)buildWindow.Invoke(_window, new object[] { _panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        VisualElement windowEle = _windowEle();
        Assert.IsNotNull(windowEle);
        windowEle.style.position = Position.Absolute;
        windowEle.style.left = 40f;
        windowEle.style.top = 40f;
        if (windowEle.parent != _panel.visualTree)
            _panel.visualTree.Add(windowEle);

        FieldInfo moField = typeof(L2Window).GetField("_mouseOverDetection", AnyInstance);
        if (moField?.GetValue(_window) is MouseOverDetectionManipulator mo)
        {
            windowEle.RemoveManipulator(mo);
            moField.SetValue(_window, null);
        }

        ForceLayout(out _);
    }

    static void AssertScrollGradeFromTables(int itemId, ItemGrade expectedResolved)
    {
        AbstractItem item = TablePacketServices.Items.GetItem(itemId);
        Assert.IsNotNull(item, "missing itemId " + itemId + " in ItemTable");
        Assert.AreEqual(
            ItemGrade.none,
            item.Itemgrp.Grade,
            "etcitemgrp grade column is 0 for scroll " + itemId);

        string icon = null;
        if (item is EtcItem etc && etc.EtcItemgrp != null)
            icon = etc.EtcItemgrp.Icon;

        Assert.AreEqual(
            expectedResolved,
            ItemEnchantSessionState.ResolveEnchantScrollGrade(itemId, item.Itemgrp.Grade, icon),
            "ResolveEnchantScrollGrade for scroll itemId=" + itemId);

        if (ItemEnchantSessionState.GradeFromEnchantScrollIcon(icon) != expectedResolved
            && ItemEnchantSessionState.TryGetInterludeEnchantScrollGrade(itemId, out ItemGrade tableGrade))
        {
            Assert.AreEqual(
                expectedResolved,
                tableGrade,
                "itemId table must match etcitemgrp for scroll " + itemId);
        }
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

    void BootstrapEnchantInventory(
        out int weaponScrollOid,
        out int weaponOid,
        out int armorScrollOid,
        out int armorOid,
        out int wrongGradeWeaponOid)
    {
        int dWeaponId = FindWeaponItemId(ItemGrade.d);
        int cWeaponId = FindWeaponItemId(ItemGrade.c);
        int dArmorId = FindArmorItemId(ItemGrade.d);
        Assert.Greater(dWeaponId, 0, "no D-grade weapon in item tables");
        Assert.Greater(cWeaponId, 0, "no C-grade weapon in item tables");
        Assert.Greater(dArmorId, 0, "no D-grade armor in item tables");

        weaponScrollOid = 7001;
        armorScrollOid = 7002;
        weaponOid = 7010;
        armorOid = 7011;
        wrongGradeWeaponOid = 7012;

        var rows = new List<CharacterInventory.Row>
        {
            MakeRow(weaponScrollOid, DWeaponScrollItemId, "etc"),
            MakeRow(armorScrollOid, DArmorScrollItemId, "etc"),
            MakeRow(weaponOid, dWeaponId, "weapon"),
            MakeRow(armorOid, dArmorId, "armor"),
            MakeRow(wrongGradeWeaponOid, cWeaponId, "weapon"),
        };

        LogAssert.ignoreFailingMessages = true;
        try
        {
            _inventory.ReplaceFromServer(rows, 1);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    void BootstrapEnchantInventory(out int weaponScrollOid, out int weaponOid, out int armorScrollOid, out int armorOid)
    {
        BootstrapEnchantInventory(
            out weaponScrollOid,
            out weaponOid,
            out armorScrollOid,
            out armorOid,
            out _);
    }

    static CharacterInventory.Row MakeRow(int objectId, int itemId, string kind) =>
        new CharacterInventory.Row
        {
            ObjectId = objectId,
            ItemId = itemId,
            Count = 1,
            EnchantLevel = 0,
            EquippedSlot = -1,
            BodySlot = "",
            Kind = kind,
        };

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

    void ForceLayout(out float txtTitleHeight)
    {
        txtTitleHeight = float.NaN;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "Panel.ApplyStyles reflection failed");
        Assert.IsNotNull(validateLayout, "Panel.ValidateLayout reflection failed");
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);

        if (_window != null)
        {
            VisualElement body = _windowEle()?.Q(InterludeWindowTitleChrome.BodyName);
            Label txtTitle = body?.Q<Label>("txtTitle");
            if (txtTitle != null)
                txtTitleHeight = txtTitle.resolvedStyle.height;
        }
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

    HashSet<int> CollectVisibleEnchantItemObjectIds()
    {
        var ids = new HashSet<int>();
        FieldInfo slotsField = typeof(EnchantWindow).GetField("_slots", AnyInstance);
        var slots = (IList)slotsField.GetValue(_window);
        for (int i = 0; i < slots.Count; i++)
        {
            ItemInstance item = GetSlotItem(slots[i]);
            if (item != null)
                ids.Add(item.ObjectId);
        }

        return ids;
    }
}
