using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2634: Interlude ItemEnchantWnd layout (256x401, itemenchant_back, title chrome, txtTitle,
/// ItemWnd 6x9 grid, btnOK/btnCancel), session state machine, scroll eligibility, and audio/anim assets.
/// </summary>
public sealed class ItemEnchantWndLayoutAndStateEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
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
}
