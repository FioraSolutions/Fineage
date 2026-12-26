using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public class OptionWndNativeUiEditModeTests
{
    GameObject _hostGo;
    PanelSettings _panelSettings;
    VisualElement _panelRoot;
    InMemoryOptionWndStore _store;
    OptionWndController _wnd;

    [SetUp]
    public void SetUp()
    {
        _hostGo = new GameObject("OptionWndTestHost");
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        UIDocument doc = _hostGo.AddComponent<UIDocument>();
        doc.panelSettings = _panelSettings;
        _panelRoot = doc.rootVisualElement;
        _store = new InMemoryOptionWndStore(OptionWndState.CreateDefault());
        _wnd = new OptionWndController(_store);
        _panelRoot.Add(_wnd);
    }

    [TearDown]
    public void TearDown()
    {
        _wnd?.CloseAllPopups();
        _wnd?.RemoveFromHierarchy();
        if (_hostGo != null)
            Object.DestroyImmediate(_hostGo);
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
    }


    static void RunLayoutPass(VisualElement element)
    {
        Assert.IsNotNull(element.panel, "Element must be attached to a live IPanel before layout");
        object panel = element.panel;
        System.Type type = panel.GetType();
        MethodInfo method = null;
        while (type != null && method == null)
        {
            method = type.GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null)
                method = type.GetMethod("UpdateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            type = type.BaseType;
        }
        Assert.IsNotNull(method, "Could not find a panel layout pass method (ValidateLayout/UpdateLayout)");
        method.Invoke(panel, null);
    }

    static bool Overlaps(Rect a, Rect b)
    {
        const float eps = 0.5f;
        return a.xMin < b.xMax - eps && a.xMax > b.xMin + eps && a.yMin < b.yMax - eps && a.yMax > b.yMin + eps;
    }

    static void SimulateClick(Button button)
    {
        Assert.IsNotNull(button.panel, "Button must be attached to a live IPanel for real UI event dispatch");
        using (ClickEvent evt = ClickEvent.GetPooled())
        {
            evt.target = button;
            button.SendEvent(evt);
        }
    }

    [Test]
    public void All_required_interlude_optionwnd_assets_load_cleanly()
    {
        Assert.IsNotNull(Resources.Load<VisualTreeAsset>(OptionWndAssets.UxmlResourcePath),
            "Missing UXML: " + OptionWndAssets.UxmlResourcePath);
        Assert.IsNotNull(Resources.Load<StyleSheet>(OptionWndAssets.UssResourcePath),
            "Missing USS: " + OptionWndAssets.UssResourcePath);

        foreach (string path in OptionWndAssets.RequiredTexturePaths)
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(path),
                "Missing required Interlude texture: Resources/" + path + ".png");
        }
    }

    [Test]
    public void Window_builds_with_three_interlude_tabs_and_switches_cleanly()
    {
        Assert.IsTrue(_wnd.IsInitialized);
        Assert.IsNotNull(_wnd.panel);
        Assert.AreEqual(OptionWndTab.Video, _wnd.ActiveTab);

        VisualElement videoPage = _wnd.Q<VisualElement>("VideoTabPage");
        VisualElement audioPage = _wnd.Q<VisualElement>("AudioTabPage");
        VisualElement gamePage = _wnd.Q<VisualElement>("GameTabPage");
        Button videoTabBtn = _wnd.Q<Button>("VideoTabButton");
        Button audioTabBtn = _wnd.Q<Button>("AudioTabButton");
        Button gameTabBtn = _wnd.Q<Button>("GameTabButton");

        Assert.AreEqual(DisplayStyle.Flex, videoPage.style.display.value);
        Assert.AreEqual(DisplayStyle.None, audioPage.style.display.value);
        Assert.AreEqual(DisplayStyle.None, gamePage.style.display.value);
        Assert.IsTrue(videoTabBtn.ClassListContains("optionwnd-tab-btn--active"));

        SimulateClick(audioTabBtn);
        Assert.AreEqual(OptionWndTab.Audio, _wnd.ActiveTab);
        Assert.AreEqual(DisplayStyle.None, videoPage.style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, audioPage.style.display.value);
        Assert.AreEqual(DisplayStyle.None, gamePage.style.display.value);
        Assert.IsTrue(audioTabBtn.ClassListContains("optionwnd-tab-btn--active"));
        Assert.IsFalse(videoTabBtn.ClassListContains("optionwnd-tab-btn--active"));

        SimulateClick(gameTabBtn);
        Assert.AreEqual(OptionWndTab.Game, _wnd.ActiveTab);
        Assert.AreEqual(DisplayStyle.None, videoPage.style.display.value);
        Assert.AreEqual(DisplayStyle.None, audioPage.style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, gamePage.style.display.value);
        Assert.IsTrue(gameTabBtn.ClassListContains("optionwnd-tab-btn--active"));
        Assert.IsFalse(audioTabBtn.ClassListContains("optionwnd-tab-btn--active"));
    }

    [Test]
    public void All_interlude_controls_across_video_audio_and_game_tabs_exist()
    {
        // 14 Video + 2 Game = 16 Interlude combo boxes
        string[] combos =
        {
            "ResBox", "RefreshRateBox", "GammaBox", "TextureBox", "ModelBox", "AnimBox",
            "TerrainBox", "CharBox", "PawnBox", "ReflectBox", "AABox",
            "CaptureBox", "HDRBox", "WeatherEffectComboBox",
            "LanguageBox", "LootingBox",
        };
        foreach (string name in combos)
            Assert.IsNotNull(_wnd.GetComboBox(name), "Missing ComboBox: " + name);

        // 4 Audio 6-tick sliders
        string[] sliders =
        {
            "EffectVolumeSliderCtrl", "MusicVolumeSliderCtrl",
            "SystemVolumeSliderCtrl", "TutorialVolumeSliderCtrl",
        };
        foreach (string name in sliders)
            Assert.IsNotNull(_wnd.Q<OptionWndTickSlider>(name), "Missing SliderCtrl: " + name);

        // 5 Video + 1 Audio + 18 Game = 24 checkboxes
        string[] toggles =
        {
            "FrameBox", "ShadowBox", "DecoBox", "GPUAnimationCheckBox", "TriBox",
            "mutecheckbox",
            "OpacityBox",
            "NameBox0", "NameBox1", "NameBox2", "NameBox3", "NameBox4", "NameBox5",
            "ZoneNameBox", "GametipBox", "CursorBox", "ArrowBox",
            "EnterChatBox", "OldChatBox", "KeyboardBox", "JoypadBox",
            "CameraBox", "DuelBox", "DropItemBox",
        };
        foreach (string name in toggles)
            Assert.IsNotNull(_wnd.Q<Toggle>(name), "Missing CheckBox: " + name);
    }

    [Test]
    public void All_action_buttons_are_present_pickable_and_clickable()
    {
        Button okBtn = _wnd.Q<Button>("OkButton");
        Button cancelBtn = _wnd.Q<Button>("CancelButton");
        Button applyBtn = _wnd.Q<Button>("ApplyButton");
        Button closeBtn = _wnd.Q<Button>("CloseButton");
        Button initBtn = _wnd.Q<Button>("WindowInitBtn");

        foreach (Button btn in new[] { okBtn, cancelBtn, applyBtn, closeBtn, initBtn })
        {
            Assert.IsNotNull(btn);
            Assert.AreEqual(PickingMode.Position, btn.pickingMode, "Button not pickable: " + btn.name);
        }

        int initClicks = 0;
        _wnd.InitializeWindowsRequested += () => initClicks++;
        SimulateClick(initBtn);
        Assert.AreEqual(1, initClicks);

        int applyClicks = 0;
        _wnd.Applied += _ => applyClicks++;
        SimulateClick(applyBtn);
        Assert.AreEqual(1, applyClicks);
        Assert.AreEqual(1, _store.SaveCount);
    }

    [Test]
    public void Dropdown_popups_mount_on_panel_visual_tree_above_window_and_are_not_clipped()
    {
        VisualElement panelVisualTree = _wnd.panel.visualTree;
        Assert.IsNotNull(panelVisualTree);

        // Bottom-most Video dropdown must mount on panel.visualTree (never inside OptionWnd) and above OptionWnd
        OptionWndComboBox weatherCombo = _wnd.GetComboBox("WeatherEffectComboBox");
        Assert.IsNotNull(weatherCombo);

        weatherCombo.OpenPopup();
        Assert.IsTrue(weatherCombo.IsPopupOpen);

        VisualElement popup = weatherCombo.ActivePopup;
        Assert.IsNotNull(popup);
        Assert.AreSame(panelVisualTree, popup.parent, "Popup must mount on panel.visualTree, not inside OptionWnd");
        Assert.AreEqual(panelVisualTree.childCount - 1, panelVisualTree.IndexOf(popup),
            "Popup must be top-most child of panel.visualTree so it never opens behind OptionWnd");

        // Opening another dropdown closes the previous one
        OptionWndComboBox resCombo = _wnd.GetComboBox("ResBox");
        resCombo.OpenPopup();
        Assert.IsFalse(weatherCombo.IsPopupOpen);
        Assert.IsTrue(resCombo.IsPopupOpen);

        // Selecting an item updates draft and closes popup
        resCombo.SelectIndex(2);
        Assert.IsFalse(resCombo.IsPopupOpen);
        Assert.AreEqual(2, _wnd.DraftState.ResolutionIndex);

        // Switching tabs closes any open popup
        resCombo.OpenPopup();
        Assert.IsTrue(resCombo.IsPopupOpen);
        SimulateClick(_wnd.Q<Button>("GameTabButton"));
        Assert.IsFalse(resCombo.IsPopupOpen);

        // Bottom-most Game dropdown also mounts on panel.visualTree above OptionWnd
        OptionWndComboBox lootCombo = _wnd.GetComboBox("LootingBox");
        lootCombo.OpenPopup();
        Assert.IsTrue(lootCombo.IsPopupOpen);
        Assert.AreSame(panelVisualTree, lootCombo.ActivePopup.parent);
        Assert.AreEqual(panelVisualTree.childCount - 1, panelVisualTree.IndexOf(lootCombo.ActivePopup));
    }

    [Test]
    public void Cancel_after_apply_reverts_to_last_applied_values_not_window_open_values()
    {
        // Initial state A: TextureDetailIndex = 0, SfxVolumeTick = 4
        Assert.AreEqual(0, _wnd.CommittedState.TextureDetailIndex);
        Assert.AreEqual(4, _wnd.CommittedState.SfxVolumeTick);

        // Edit to state B and click Apply
        _wnd.GetComboBox("TextureBox").SelectIndex(2);
        _wnd.Q<OptionWndTickSlider>("EffectVolumeSliderCtrl").SetTick(1);
        SimulateClick(_wnd.Q<Button>("ApplyButton"));

        Assert.AreEqual(1, _store.SaveCount);
        Assert.AreEqual(2, _wnd.CommittedState.TextureDetailIndex);
        Assert.AreEqual(1, _wnd.CommittedState.SfxVolumeTick);

        // Edit further to state C, then click Cancel
        _wnd.GetComboBox("TextureBox").SelectIndex(1);
        _wnd.Q<OptionWndTickSlider>("EffectVolumeSliderCtrl").SetTick(5);
        Assert.AreEqual(1, _wnd.DraftState.TextureDetailIndex);
        Assert.AreEqual(5, _wnd.DraftState.SfxVolumeTick);

        OptionWndState revertedPayload = null;
        bool closed = false;
        _wnd.Reverted += s => revertedPayload = s;
        _wnd.Closed += () => closed = true;

        SimulateClick(_wnd.Q<Button>("CancelButton"));

        Assert.IsTrue(closed);
        Assert.IsNull(_wnd.parent, "Cancel should detach window from parent host");
        Assert.IsNotNull(revertedPayload);
        // Must revert to state B (last applied), NOT state A (window-open) and NOT state C
        Assert.AreEqual(2, revertedPayload.TextureDetailIndex);
        Assert.AreEqual(1, revertedPayload.SfxVolumeTick);
        Assert.AreEqual(2, _wnd.DraftState.TextureDetailIndex);
        Assert.AreEqual(1, _wnd.DraftState.SfxVolumeTick);
        Assert.AreEqual(1, _store.SaveCount, "Cancel must not write to store");
        Assert.AreEqual(2, _store.Load().TextureDetailIndex);
    }

    [Test]
    public void Ok_commits_draft_to_isolated_store_and_closes_window()
    {
        _wnd.Q<Toggle>("FrameBox").value = true;
        _wnd.Q<Toggle>("mutecheckbox").value = true;
        _wnd.GetComboBox("LootingBox").SelectIndex(3);

        bool closed = false;
        _wnd.Closed += () => closed = true;

        SimulateClick(_wnd.Q<Button>("OkButton"));

        Assert.IsTrue(closed);
        Assert.IsNull(_wnd.parent);
        Assert.AreEqual(1, _store.SaveCount);
        OptionWndState saved = _store.Load();
        Assert.IsTrue(saved.LowerDetail);
        Assert.IsTrue(saved.MuteAll);
        Assert.AreEqual(3, saved.PartyLootIndex);
    }

    [Test]
    public void Audio_sliders_clamp_to_interlude_six_tick_range_and_reset_defaults_does_not_save_until_apply()
    {
        OptionWndTickSlider musicSlider = _wnd.Q<OptionWndTickSlider>("MusicVolumeSliderCtrl");
        musicSlider.SetTick(99);
        Assert.AreEqual(OptionWndTickSlider.TickCount - 1, musicSlider.Tick);
        Assert.AreEqual(5, _wnd.DraftState.MusicVolumeTick);

        musicSlider.SetTick(-10);
        Assert.AreEqual(0, musicSlider.Tick);
        Assert.AreEqual(0, _wnd.DraftState.MusicVolumeTick);

        _wnd.ResetToDefaults();
        Assert.AreEqual(OptionWndState.CreateDefault().MusicVolumeTick, _wnd.DraftState.MusicVolumeTick);
        Assert.AreEqual(0, _store.SaveCount, "ResetToDefaults only mutates draft until Apply/OK");
    }

    [Test]
    public void Dropdown_popup_is_absolutely_positioned_below_combo_and_pick_hits_item_and_backdrop()
    {
        _panelRoot.style.width = 1280;
        _panelRoot.style.height = 720;
        RunLayoutPass(_wnd);

        OptionWndComboBox combo = _wnd.GetComboBox("ResBox");
        combo.OpenPopup();
        RunLayoutPass(combo.ActivePopup);

        VisualElement popup = combo.ActivePopup;
        Assert.IsNotNull(popup);

        Assert.AreEqual(Position.Absolute, popup.resolvedStyle.position, "Popup stylesheet must apply position:absolute on panel.visualTree");

        Rect comboBound = combo.worldBound;
        Rect popupBound = popup.worldBound;
        Rect panelBound = _panelRoot.worldBound;
        Assert.Greater(comboBound.width, 1f, "Combo must have a real layout size");
        Assert.Greater(popupBound.width, 1f, "Popup must have a real layout size");
        Assert.AreEqual(comboBound.x, popupBound.x, 1.5f, "Popup should align with combo left");
        Assert.AreEqual(comboBound.yMax, popupBound.y, 2.5f, "Popup should sit directly below its combo");
        Assert.GreaterOrEqual(popupBound.xMin, panelBound.xMin - 0.5f);
        Assert.GreaterOrEqual(popupBound.yMin, panelBound.yMin - 0.5f);
        Assert.LessOrEqual(popupBound.xMax, panelBound.xMax + 0.5f);
        Assert.LessOrEqual(popupBound.yMax, panelBound.yMax + 0.5f);

        Button second = popup.Q<Button>("ResBox_Item_1");
        Assert.IsNotNull(second);
        Vector2 itemCenter = second.worldBound.center;
        VisualElement pickedItem = _wnd.panel.Pick(itemCenter);
        Assert.IsNotNull(pickedItem);
        Assert.IsTrue(pickedItem == second || second.Contains(pickedItem), "panel.Pick on the second item should return that item, got " + (pickedItem != null ? pickedItem.name : "null"));

        VisualElement backdrop = _wnd.panel.visualTree.Q("ResBox_Backdrop");
        Assert.IsNotNull(backdrop);
        Vector2 outside = new Vector2(panelBound.xMin + 4f, panelBound.yMin + 4f);
        if (popupBound.Contains(outside))
            outside = new Vector2(panelBound.xMax - 4f, panelBound.yMax - 4f);
        VisualElement pickedOutside = _wnd.panel.Pick(outside);
        Assert.AreSame(backdrop, pickedOutside, "panel.Pick outside the list should return the backdrop");

        using (ClickEvent evt = ClickEvent.GetPooled())
        {
            evt.target = backdrop;
            backdrop.SendEvent(evt);
        }
        Assert.IsFalse(combo.IsPopupOpen);
        Assert.IsNull(_wnd.panel.visualTree.Q("ResBox_Popup"));
        Assert.IsNull(_wnd.panel.visualTree.Q("ResBox_Backdrop"));
    }

    [Test]
    public void Dropdown_near_bottom_edge_flips_above_combo_and_stays_inside_panel()
    {
        _panelRoot.style.width = 1280;
        _panelRoot.style.height = 720;
        _wnd.SelectTab(OptionWndTab.Game);
        RunLayoutPass(_wnd);

        OptionWndComboBox loot = _wnd.GetComboBox("LootingBox");
        loot.OpenPopup();
        RunLayoutPass(loot.ActivePopup);

        VisualElement popup = loot.ActivePopup;
        Assert.AreEqual(Position.Absolute, popup.resolvedStyle.position);
        Rect comboBound = loot.worldBound;
        Rect popupBound = popup.worldBound;
        Rect panelBound = _panelRoot.worldBound;
        bool below = Mathf.Abs(popupBound.y - comboBound.yMax) <= 2.5f;
        bool above = Mathf.Abs(popupBound.yMax - comboBound.y) <= 2.5f;
        Assert.IsTrue(below || above, "Popup must sit directly below the combo or flip above it");
        Assert.GreaterOrEqual(popupBound.yMin, panelBound.yMin - 0.5f);
        Assert.LessOrEqual(popupBound.yMax, panelBound.yMax + 0.5f);
        Assert.GreaterOrEqual(popupBound.xMin, panelBound.xMin - 0.5f);
        Assert.LessOrEqual(popupBound.xMax, panelBound.xMax + 0.5f);
    }

    [Test]
    public void Removing_window_while_dropdown_is_open_removes_popup_and_backdrop()
    {
        OptionWndComboBox combo = _wnd.GetComboBox("ResBox");
        combo.OpenPopup();
        Assert.IsTrue(combo.IsPopupOpen);
        Assert.IsNotNull(_wnd.panel.visualTree.Q("ResBox_Popup"));
        Assert.IsNotNull(_wnd.panel.visualTree.Q("ResBox_Backdrop"));

        VisualElement panelTree = _wnd.panel.visualTree;
        _wnd.RemoveFromHierarchy();

        Assert.IsNull(panelTree.Q("ResBox_Popup"), "Popup must not remain after the window is removed");
        Assert.IsNull(panelTree.Q("ResBox_Backdrop"), "Backdrop must not remain after the window is removed");
    }

    [Test]
    public void Sibling_interactive_controls_do_not_overlap_on_any_tab()
    {
        _panelRoot.style.width = 1280;
        _panelRoot.style.height = 720;
        RunLayoutPass(_wnd);

        AssertNoOverlap(OptionWndTab.Video, "VideoTabPage");
        AssertNoOverlap(OptionWndTab.Audio, "AudioTabPage");
        AssertNoOverlap(OptionWndTab.Game, "GameTabPage");
    }

    void AssertNoOverlap(OptionWndTab tab, string pageName)
    {
        _wnd.SelectTab(tab);
        RunLayoutPass(_wnd);
        VisualElement page = _wnd.Q<VisualElement>(pageName);
        var controls = new System.Collections.Generic.List<VisualElement>();
        page.Query<VisualElement>().ForEach(el =>
        {
            if (el is OptionWndComboBox || el is OptionWndTickSlider || el is Toggle || el is Button)
                controls.Add(el);
        });
        Assert.Greater(controls.Count, 1, pageName + " should contain interactive controls");
        for (int i = 0; i < controls.Count; i++)
        {
            Rect a = controls[i].worldBound;
            Assert.Greater(a.width, 1f, controls[i].name + " has no layout width");
            Assert.Greater(a.height, 1f, controls[i].name + " has no layout height");
            for (int j = i + 1; j < controls.Count; j++)
            {
                Rect b = controls[j].worldBound;
                Assert.IsFalse(Overlaps(a, b), pageName + ": " + controls[i].name + " overlaps " + controls[j].name + " " + a + " vs " + b);
            }
        }
    }
}
