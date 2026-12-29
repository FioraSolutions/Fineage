using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Comprehensive EditMode tests for native Interlude ShortcutWnd / SkillbarWindow migration.
/// </summary>
public sealed class ShortcutWndNativeUiEditModeTests
{
    GameObject _go;
    SkillbarWindow _window;
    VisualElement _hostRoot;

    [SetUp]
    public void SetUp()
    {
        ClearSkillbarPrefs();
        _go = new GameObject("ShortcutWndTestHost");
        _window = _go.AddComponent<SkillbarWindow>();
        SkillbarPacketServices.Bind(skillbar: _window, shortcuts: null, inventory: null);
        _hostRoot = new VisualElement();
        _hostRoot.style.width = 1920f;
        _hostRoot.style.height = 1080f;
    }

    [TearDown]
    public void TearDown()
    {
        ClearSkillbarPrefs();
        SkillbarPacketServices.Bind(skillbar: null, shortcuts: null, inventory: null);
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    static void ClearSkillbarPrefs()
    {
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefLeft);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefTop);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefMenuWidthMigrated);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefLocked);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefVertical);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefExpandedCount);
    }

    [Test]
    public void Horizontal_and_vertical_uxml_match_xdat_geometry_and_structure()
    {
        _window.BuildForEditModeTests(_hostRoot);

        Assert.AreEqual(3, PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT, "Max rows must be 3");
        Assert.AreEqual(3, SkillbarHotkeyRepeatEngine.BarCount, "Hotkey engine BarCount must be 3");
        Assert.AreEqual(6, _window.Skillbars.Count, "3 horizontal + 3 vertical bars");

        // Horizontal main bar
        VisualElement hMain = _window.Skillbars[0].RootElement;
        Assert.AreEqual(504f, hMain.style.width.value.value, 0.01f);
        Assert.AreEqual(46f, hMain.style.height.value.value, 0.01f);
        Assert.IsNotNull(hMain.Q("ShortcutBack"));
        Assert.IsNotNull(hMain.Q("DragArea")?.Q(InterludeSmallWndLeftRail.ElementName), "Horizontal left 12 px rail");
        Assert.IsNotNull(hMain.Q<Label>("PageNumTextBox"), "PageNumTextBox must be Label");
        Assert.IsNull(hMain.Q<TextField>("PageNumTextBox"), "PageNumTextBox must not be TextField");
        Assert.IsNull(hMain.Q("TooltipBtn"), "TooltipBtn must be removed");
        Assert.IsNull(hMain.Q("Darkener"), "Darkener must be removed");
        Assert.IsNotNull(hMain.Q<Button>("RotateBtn"));
        Assert.IsNotNull(hMain.Q<Button>("LockBtn"));
        Assert.IsNotNull(hMain.Q<Button>("UnlockBtn"));

        // Exactly 2 visible button slots on right: RotateBtn + (LockBtn XOR UnlockBtn)
        VisualElement footer = hMain.Q("Footer");
        Assert.AreEqual(3, footer.childCount, "Footer holds only RotateBtn, LockBtn, UnlockBtn");

        // Vertical main bar
        VisualElement vMain = _window.Skillbars[3].RootElement;
        Assert.AreEqual(46f, vMain.style.width.value.value, 0.01f);
        Assert.AreEqual(504f, vMain.style.height.value.value, 0.01f);
        Assert.IsNotNull(vMain.Q("DragArea")?.Q(InterludeSmallWndLeftRail.TopElementName), "Vertical top 12 px rail");
        Assert.IsNull(vMain.Q("TooltipBtn"));
    }

    [Test]
    public void Rows_2_and_3_hide_F_key_label_textures_row_1_keeps_them()
    {
        _window.BuildForEditModeTests(_hostRoot);

        for (int row = 0; row < 3; row++)
        {
            VisualElement root = _window.Skillbars[row].RootElement;
            for (int i = 1; i <= 12; i++)
            {
                VisualElement fTex = root.Q("F" + i + "Tex");
                Assert.IsNotNull(fTex, "row " + row + " F" + i + "Tex");
                if (row == 0)
                    Assert.AreNotEqual(DisplayStyle.None, fTex.style.display.value,
                        "row 1 must show F" + i + " label");
                else
                    Assert.AreEqual(DisplayStyle.None, fTex.style.display.value,
                        "row " + (row + 1) + " must hide F" + i + " label");
            }
        }
    }

    [Test]
    public void Slot_numbers_are_siblings_above_anchors_visible_on_empty_slots_and_survive_reset()
    {
        _window.BuildForEditModeTests(_hostRoot);

        AbstractSkillbar hMain = _window.Skillbars[0];
        VisualElement root = hMain.RootElement;

        for (int i = 1; i <= 12; i++)
        {
            VisualElement cell = root.Q("SlotCell" + i);
            VisualElement anchor = root.Q("SlotAnchor" + i);
            VisualElement fTex = root.Q("F" + i + "Tex");
            Assert.IsNotNull(cell, "SlotCell" + i);
            Assert.IsNotNull(anchor, "SlotAnchor" + i);
            Assert.IsNotNull(fTex, "F" + i + "Tex");
            Assert.AreSame(cell, anchor.parent);
            Assert.AreSame(cell, fTex.parent);
            Assert.Greater(cell.IndexOf(fTex), cell.IndexOf(anchor), "F#Tex must render above SlotAnchor (and above ToggleShine)");
            Assert.AreEqual(PickingMode.Ignore, fTex.pickingMode);
            Assert.AreNotEqual(DisplayStyle.None, fTex.style.display.value);
        }

        // ResetShortcuts clears anchors only — F1Tex..F12Tex must stay intact and visible.
        hMain.ResetShortcuts();
        for (int i = 1; i <= 12; i++)
        {
            VisualElement fTex = root.Q("F" + i + "Tex");
            Assert.IsNotNull(fTex, "F" + i + "Tex must survive ResetShortcuts");
            Assert.AreNotEqual(DisplayStyle.None, fTex.style.display.value);
        }
    }

    [Test]
    public void Expand_cycles_1_to_2_to_3_to_1_and_pages_wrap_1_to_10_independently()
    {
        _window.BuildForEditModeTests(_hostRoot);

        // Start: 1 row visible, pages 1/2/3
        Assert.AreEqual(0, _window.ExpandedSkillbarCount);
        Assert.AreEqual("1", _window.Skillbars[0].RootElement.Q<Label>("PageNumTextBox").text);
        Assert.AreEqual("2", _window.Skillbars[1].RootElement.Q<Label>("PageNumTextBox").text);
        Assert.AreEqual("3", _window.Skillbars[2].RootElement.Q<Label>("PageNumTextBox").text);

        // Extra rows hide Footer, ExpandButton, ReduceButton
        for (int r = 1; r <= 2; r++)
        {
            VisualElement extra = _window.Skillbars[r].RootElement;
            Assert.AreEqual(DisplayStyle.None, extra.Q("Footer").style.display.value);
            Assert.AreEqual(DisplayStyle.None, extra.Q("ExpandButton").style.display.value);
            Assert.AreEqual(DisplayStyle.None, extra.Q("ReduceButton").style.display.value);
        }

        // Cycle 1 -> 2 -> 3 -> 1
        _window.AddSkillbar();
        Assert.AreEqual(1, _window.ExpandedSkillbarCount);
        Assert.AreEqual(DisplayStyle.Flex, _window.Skillbars[0].RootElement.Q("ExpandButton").style.display.value);
        Assert.AreEqual(DisplayStyle.None, _window.Skillbars[0].RootElement.Q("ReduceButton").style.display.value);

        _window.AddSkillbar();
        Assert.AreEqual(2, _window.ExpandedSkillbarCount);
        Assert.AreEqual(DisplayStyle.None, _window.Skillbars[0].RootElement.Q("ExpandButton").style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, _window.Skillbars[0].RootElement.Q("ReduceButton").style.display.value);

        _window.AddSkillbar();
        Assert.AreEqual(0, _window.ExpandedSkillbarCount);
        Assert.AreEqual(DisplayStyle.Flex, _window.Skillbars[0].RootElement.Q("ExpandButton").style.display.value);

        // Page wrap-around 1 -> 10 (prev) and 10 -> 1 (next), plus two rows on same page
        _window.Skillbars[0].StepPage(-1);
        Assert.AreEqual(9, _window.Skillbars[0].Page);
        Assert.AreEqual("10", _window.Skillbars[0].RootElement.Q<Label>("PageNumTextBox").text);

        _window.Skillbars[0].StepPage(+1);
        Assert.AreEqual(0, _window.Skillbars[0].Page);
        Assert.AreEqual("1", _window.Skillbars[0].RootElement.Q<Label>("PageNumTextBox").text);

        // Put row 2 on page 1 too (same page as row 1)
        _window.OnPageChanged(1, 0);
        Assert.AreEqual(0, _window.Skillbars[0].Page);
        Assert.AreEqual(0, _window.Skillbars[1].Page);
    }

    [Test]
    public void Cooldown_updates_vertical_and_duplicate_slots_and_survives_page_switch()
    {
        float fakeTime = 100f;
        _window.CooldownClock = () => fakeTime;
        _window.BuildForEditModeTests(_hostRoot);

        // Put skill 1177 on page 0 slot 0 AND page 0 slot 1 (duplicate), plus row 1 on page 0
        _window.OnPageChanged(1, 0);
        var shortcuts = new List<Shortcut>
        {
            new Shortcut(0, 0, Shortcut.TYPE_SKILL, 1177, 1),
            new Shortcut(1, 0, Shortcut.TYPE_SKILL, 1177, 1),
        };
        _window.UpdateAllShortcuts(shortcuts);

        _window.ShowCooldown(1177, Shortcut.TYPE_SKILL, 5000);

        List<SkillbarSlot> matches = _window.GetAllSlotsBySkillId(1177, Shortcut.TYPE_SKILL);
        // 2 slots on row 0 horiz + 2 on row 1 horiz + 2 on row 0 vert + 2 on row 1 vert = 8 slots!
        Assert.AreEqual(8, matches.Count, "All horizontal, vertical, and duplicate slots must match");
        foreach (SkillbarSlot slot in matches)
        {
            Assert.AreEqual(DisplayStyle.Flex, slot.GetReuseElement().style.display.value,
                "Every matching slot (including vertical and duplicates) must show cooldown");
        }

        // Switch row 0 away to page 1, advance 2s (3s left), switch back to page 0 -> cooldown preserved!
        fakeTime = 102f;
        _window.OnPageChanged(0, 1);
        _window.UpdateAllShortcuts(shortcuts);
        _window.OnPageChanged(0, 0);
        _window.UpdateAllShortcuts(shortcuts);

        Assert.AreEqual(DisplayStyle.Flex, _window.Skillbars[0].BarSlots[0].GetReuseElement().style.display.value,
            "Active cooldown must be restored after switching page away and back");
        Assert.AreEqual(DisplayStyle.Flex, _window.Skillbars[3].BarSlots[0].GetReuseElement().style.display.value,
            "Vertical slot cooldown must also be restored after page switch");

        // Advance past expiry (6s elapsed) -> cooldown no longer reapplied
        fakeTime = 106f;
        _window.UpdateAllShortcuts(shortcuts);
        Assert.AreNotEqual(DisplayStyle.Flex, _window.Skillbars[0].BarSlots[0].GetReuseElement().style.display.value);
    }

    [Test]
    public void Lock_semantics_match_interlude_and_block_item_and_action_adds()
    {
        _window.BuildForEditModeTests(_hostRoot);

        VisualElement hMain = _window.Skillbars[0].RootElement;
        VisualElement vMain = _window.Skillbars[3].RootElement;

        // Unlocked by default -> UnlockBtn visible, LockBtn hidden
        Assert.IsFalse(_window.Locked);
        Assert.AreEqual(DisplayStyle.Flex, hMain.Q("UnlockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.None, hMain.Q("LockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, vMain.Q("UnlockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.None, vMain.Q("LockBtn").style.display.value);

        // Lock -> LockBtn visible, UnlockBtn hidden
        _window.ToggleLockSkillBar();
        Assert.IsTrue(_window.Locked);
        Assert.AreEqual(DisplayStyle.Flex, hMain.Q("LockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.None, hMain.Q("UnlockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, vMain.Q("LockBtn").style.display.value);
        Assert.AreEqual(DisplayStyle.None, vMain.Q("UnlockBtn").style.display.value);

        // Verify AddItemToSkillbar and AddActionToSkillbar return early without NRE when Locked == true
        var mgrGo = new GameObject("SlotManagerLockTest");
        try
        {
            var mgr = mgrGo.AddComponent<L2SlotManager>();
            MethodInfo addItem = typeof(L2SlotManager).GetMethod("AddItemToSkillbar", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo addAction = typeof(L2SlotManager).GetMethod("AddActionToSkillbar", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(addItem);
            Assert.IsNotNull(addAction);
            // _draggedSlot is null; if Locked did not short-circuit, these would throw NullReferenceException.
            Assert.DoesNotThrow(() => addItem.Invoke(mgr, null), "Locked skillbar must block AddItemToSkillbar");
            Assert.DoesNotThrow(() => addAction.Invoke(mgr, null), "Locked skillbar must block AddActionToSkillbar");
        }
        finally
        {
            Object.DestroyImmediate(mgrGo);
        }
    }

    [Test]
    public void Rotate_roundtrip_edge_clamp_and_persistence_restore()
    {
        // Round-trip in center preserves BottomRight corner exactly
        Vector2 toVert = SkillbarWindow.ComputeRotatedTopLeft(700f, 900f, 504f, 46f, 46f, 504f, 1920f, 1080f);
        Assert.AreEqual(700f + 504f - 46f, toVert.x, 0.01f);
        Assert.AreEqual(900f + 46f - 504f, toVert.y, 0.01f);

        Vector2 backHoriz = SkillbarWindow.ComputeRotatedTopLeft(toVert.x, toVert.y, 46f, 504f, 504f, 46f, 1920f, 1080f);
        Assert.AreEqual(700f, backHoriz.x, 0.01f);
        Assert.AreEqual(900f, backHoriz.y, 0.01f);

        // Near top-left screen edge: clamps X >= 0 and Y >= 0
        Vector2 clamped = SkillbarWindow.ComputeRotatedTopLeft(10f, 10f, 504f, 46f, 46f, 504f, 1920f, 1080f);
        Assert.GreaterOrEqual(clamped.x, 0f);
        Assert.GreaterOrEqual(clamped.y, 0f);

        // Persistence: lock + vertical + 2 expanded rows survive rebuild, pages reset to 1/2/3
        _window.BuildForEditModeTests(_hostRoot);
        Assert.IsFalse(_window.Vertical, "Default orientation is horizontal");
        _window.ToggleLockSkillBar();
        _window.ToggleRotate();
        _window.AddSkillbar();
        _window.AddSkillbar();
        _window.OnPageChanged(0, 7);

        var go2 = new GameObject("ShortcutWndTestHost2");
        try
        {
            var win2 = go2.AddComponent<SkillbarWindow>();
            SkillbarPacketServices.Bind(skillbar: win2, shortcuts: null, inventory: null);
            var host2 = new VisualElement();
            host2.style.width = 1920f;
            host2.style.height = 1080f;
            win2.BuildForEditModeTests(host2);

            Assert.IsTrue(win2.Locked, "Lock state must persist");
            Assert.IsTrue(win2.Vertical, "Orientation must persist");
            Assert.AreEqual(2, win2.ExpandedSkillbarCount, "Expanded row count must persist");
            Assert.AreEqual(0, win2.Skillbars[0].Page, "Row 0 page resets to 1 on startup");
            Assert.AreEqual(1, win2.Skillbars[1].Page, "Row 1 page resets to 2 on startup");
            Assert.AreEqual(2, win2.Skillbars[2].Page, "Row 2 page resets to 3 on startup");
        }
        finally
        {
            Object.DestroyImmediate(go2);
        }
    }

    [Test]
    public void Interlude_shortcut_textures_and_catalog_have_expected_dimensions()
    {
        Assert.AreEqual(504f, InterludeHudWindowCatalog.ShortcutWnd.Width, 0.01f);
        Assert.AreEqual(46f, InterludeHudWindowCatalog.ShortcutWnd.Height, 0.01f);

        Texture2D backH = Resources.Load<Texture2D>("Data/UI/ShortCut/Interlude/ShortCut_Interlude_Back");
        Texture2D backV = Resources.Load<Texture2D>("Data/UI/ShortCut/Interlude/ShortCut_Interlude_BackV");
        Assert.IsNotNull(backH, "ShortCut_Interlude_Back must load");
        Assert.IsNotNull(backV, "ShortCut_Interlude_BackV must load");
        Assert.AreEqual(492, backH.width);
        Assert.AreEqual(46, backH.height);
        Assert.AreEqual(46, backV.width);
        Assert.AreEqual(492, backV.height);

        foreach (string path in InterludeHudWindowCatalog.ShortcutWnd.TextureResourcePaths)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            Assert.IsNotNull(tex, "Missing catalog texture: " + path);
        }

        for (int i = 1; i <= 12; i++)
        {
            Texture2D f = Resources.Load<Texture2D>($"Data/UI/ShortCut/Interlude/ShortCut_Interlude_F{i:02d}");
            Assert.IsNotNull(f, $"Missing F{i:02d}");
            Assert.AreEqual(16, f.width);
            Assert.AreEqual(16, f.height);
        }
    }

    [Test]
    public void GetShortcutByPosition_resolves_global_slot_across_pages()
    {
        _window.BuildForEditModeTests(_hostRoot);
        var sc = new Shortcut(5, 2, Shortcut.TYPE_SKILL, 1177, 1); // global slot = 2*12 + 5 = 29
        _window.UpdateAllShortcuts(new List<Shortcut> { sc });

        Shortcut found = _window.GetShortcutByPosition(29);
        Assert.IsNotNull(found, "Global slot 29 (page 2, slot 5) must resolve");
        Assert.AreEqual(1177, found.Id);
    }
}
