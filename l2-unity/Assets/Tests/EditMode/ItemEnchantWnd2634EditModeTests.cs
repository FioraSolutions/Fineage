using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2634: Interlude ItemEnchantWnd rebuild (xdat layout, 1:1 cropped itemenchant_back under 20px title bar,
/// 6x9 ItemWnd grid, unclipped btnOK/btnCancel, enchant animation frames, Interlude audio tokens, state machine, fail-loud).
/// </summary>
public sealed class ItemEnchantWnd2634EditModeTests
{
    private static string RepoRoot() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    [Test]
    public void ApplyLayout_builds_interlude_256x401_plate_with_unclipped_controls_and_6x9_grid()
    {
        var host = new VisualElement { name = "ItemEnchantWnd" };

        bool ok = InterludeItemEnchantWnd.ApplyLayout(
            host,
            out VisualElement body,
            out VisualElement itemWnd,
            out Label txtTitle,
            out Button btnOk,
            out Button btnCancel,
            out VisualElement animOverlay);

        Assert.IsTrue(ok);
        Assert.IsNotNull(body);
        Assert.IsNotNull(itemWnd);
        Assert.IsNotNull(txtTitle);
        Assert.IsNotNull(btnOk);
        Assert.IsNotNull(btnCancel);
        Assert.IsNotNull(animOverlay);

        // Window dimensions from interface.xdat
        Assert.AreEqual(256f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(401f, host.style.height.value.value, 0.01f);

        // Interlude title chrome (20px) + close button + drag area
        VisualElement titleBar = host.Q<VisualElement>(InterludeWindowTitleChrome.TitleBarName);
        Assert.IsNotNull(titleBar);
        Assert.IsTrue(titleBar.ClassListContains("drag-area"));
        Assert.IsNotNull(titleBar.Q<VisualElement>(InterludeWindowTitleChrome.CloseButtonName));
        Assert.IsNotNull(titleBar.Q<Label>(InterludeWindowTitleChrome.TitleLabelName));

        // itemenchant_back placed directly below 20px title bar, 1:1 cropped (not stretched)
        VisualElement backPlate = body.Q<VisualElement>(InterludeItemEnchantWnd.BackPlateName);
        Assert.IsNotNull(backPlate);
        Assert.AreEqual(0, body.IndexOf(backPlate));
        Assert.AreEqual(20f, backPlate.style.top.value.value, 0.01f);
        Assert.AreEqual(256f, backPlate.style.width.value.value, 0.01f);
        Assert.AreEqual(381f, backPlate.style.height.value.value, 0.01f);
        Assert.IsNotNull(backPlate.style.backgroundImage.value.texture);

        // txtTitle sits cleanly below the 20px title bar (y=32) and does not overlap border
        Assert.AreEqual(11f, txtTitle.style.left.value.value, 0.01f);
        Assert.AreEqual(32f, txtTitle.style.top.value.value, 0.01f);

        // ItemWnd 6x9 grid @ (9, 48), 240x318, 54 cells stamped
        Assert.AreEqual(9f, itemWnd.style.left.value.value, 0.01f);
        Assert.AreEqual(48f, itemWnd.style.top.value.value, 0.01f);
        Assert.AreEqual(240f, itemWnd.style.width.value.value, 0.01f);
        Assert.AreEqual(318f, itemWnd.style.height.value.value, 0.01f);
        Assert.AreEqual(54, itemWnd.childCount);
        Assert.IsNotNull(itemWnd.Q<VisualElement>(InterludeItemGrid.CellName(0)));
        Assert.IsNotNull(itemWnd.Q<VisualElement>(InterludeItemGrid.CellName(53)));

        // btnOK and btnCancel sit cleanly inside the 401px window (372 + 23 = 395 <= 401)
        Assert.AreEqual(51f, btnOk.style.left.value.value, 0.01f);
        Assert.AreEqual(372f, btnOk.style.top.value.value, 0.01f);
        Assert.AreEqual(76f, btnOk.style.width.value.value, 0.01f);
        Assert.AreEqual(23f, btnOk.style.height.value.value, 0.01f);
        Assert.LessOrEqual(btnOk.style.top.value.value + btnOk.style.height.value.value, 401f);

        Assert.AreEqual(131f, btnCancel.style.left.value.value, 0.01f);
        Assert.AreEqual(372f, btnCancel.style.top.value.value, 0.01f);
        Assert.AreEqual(76f, btnCancel.style.width.value.value, 0.01f);
        Assert.AreEqual(23f, btnCancel.style.height.value.value, 0.01f);
        Assert.LessOrEqual(btnCancel.style.top.value.value + btnCancel.style.height.value.value, 401f);

        // Animation overlay hidden initially
        Assert.AreEqual(DisplayStyle.None, animOverlay.style.display.value);
    }

    [Test]
    public void ApplyLayout_fails_loud_when_host_is_null()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"\[ItemEnchantWnd\].*null host"));

        bool ok = InterludeItemEnchantWnd.ApplyLayout(
            null,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        Assert.IsFalse(ok);
    }

    [Test]
    public void Enchant_animation_textures_and_interlude_audio_assets_exist()
    {
        VerifyTextureList(EnchantListTextures.GetNameTexturesLoading(), "loading");
        VerifyTextureList(EnchantListTextures.GetNameTexturesSuccess(), "success");
        VerifyTextureList(EnchantListTextures.GetNameTexturesFail(), "fail");

        string soundRoot = Path.Combine(RepoRoot(), "l2-unity/Assets/Resources/Data/Sounds/ItemSound");
        Assert.IsTrue(File.Exists(Path.Combine(soundRoot, "sys_enchant_success.wav")));
        Assert.IsTrue(File.Exists(Path.Combine(soundRoot, "sys_enchant_failed.wav")));
        Assert.AreEqual("ItemSound3.sys_enchant_success", InterludeItemEnchantWnd.ResultSoundToken(true));
        Assert.AreEqual("ItemSound3.sys_enchant_failed", InterludeItemEnchantWnd.ResultSoundToken(false));
    }

    [Test]
    public void State_transitions_cover_select_confirm_animate_and_cancel_handshake()
    {
        var state = new InterludeItemEnchantWnd.State();
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.Closed, state.CurrentPhase);
        Assert.IsFalse(state.AcceptsTarget);

        state.Open(scrollObjectId: 100, zoneWire: true);
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.Selecting, state.CurrentPhase);
        Assert.IsTrue(state.AcceptsTarget);
        Assert.IsFalse(state.CanConfirm());

        // Cannot select the scroll itself
        Assert.IsFalse(state.SelectTarget(100));
        Assert.IsFalse(state.CanConfirm());

        // Valid target selection and confirm
        Assert.IsTrue(state.SelectTarget(200));
        Assert.IsTrue(state.CanConfirm());
        Assert.IsTrue(state.BeginConfirm());
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.AwaitingServer, state.CurrentPhase);
        Assert.IsFalse(state.AcceptsTarget);

        // Server result triggers animation, then server-driven close does NOT send cancel
        Assert.IsTrue(state.BeginAnimation(closeAfterAnimation: true));
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.Animating, state.CurrentPhase);
        Assert.IsTrue(state.FinishAnimation());
        Assert.IsFalse(state.Close(fromServer: true));
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.Closed, state.CurrentPhase);

        // Player-driven close sends cancel
        state.Open(scrollObjectId: 101, zoneWire: true);
        Assert.IsTrue(state.Close(fromServer: false));
        Assert.AreEqual(InterludeItemEnchantWnd.Phase.Closed, state.CurrentPhase);
    }

    [Test]
    public void Helpers_format_title_result_scroll_match_and_grade_crystals()
    {
        Assert.AreEqual(
            "Item Enchant(Scroll: Enchant Weapon (Grade D))",
            InterludeItemEnchantWnd.FormatWindowTitle("Item Enchant", "Scroll: Enchant Weapon (Grade D)"));
        Assert.AreEqual("Item Enchant", InterludeItemEnchantWnd.FormatWindowTitle(null, null));

        Assert.AreEqual("Success! The item is now +4", InterludeItemEnchantWnd.FormatResultText(true, 4, 0));
        Assert.AreEqual("Failed! Obtained 120 crystal(s).", InterludeItemEnchantWnd.FormatResultText(false, 0, 120));
        Assert.AreEqual("Failed!", InterludeItemEnchantWnd.FormatResultText(false, 0, 0));

        Assert.IsTrue(InterludeItemEnchantWnd.MatchesScrollType("scrl_enchant_wp", isWeapon: true, isArmorOrJewel: false));
        Assert.IsFalse(InterludeItemEnchantWnd.MatchesScrollType("scrl_enchant_wp", isWeapon: false, isArmorOrJewel: true));
        Assert.IsTrue(InterludeItemEnchantWnd.MatchesScrollType("scrl_enchant_am", isWeapon: false, isArmorOrJewel: true));
        Assert.IsTrue(InterludeItemEnchantWnd.MatchesScrollType("scrl_enchant_ag", isWeapon: false, isArmorOrJewel: true));

        Assert.AreEqual(1458, InterludeItemEnchantWnd.CrystalItemIdForGrade("d"));
        Assert.AreEqual(1459, InterludeItemEnchantWnd.CrystalItemIdForGrade("c"));
        Assert.AreEqual(1460, InterludeItemEnchantWnd.CrystalItemIdForGrade("b"));
        Assert.AreEqual(1461, InterludeItemEnchantWnd.CrystalItemIdForGrade("a"));
        Assert.AreEqual(1462, InterludeItemEnchantWnd.CrystalItemIdForGrade("s"));
        Assert.AreEqual(0, InterludeItemEnchantWnd.CrystalItemIdForGrade("none"));
    }

    private static void VerifyTextureList(List<string> paths, string kind)
    {
        Assert.IsNotNull(paths, kind);
        Assert.Greater(paths.Count, 0, kind);
        string resourcesRoot = Path.Combine(RepoRoot(), "l2-unity/Assets/Resources");
        foreach (string raw in paths)
        {
            string normalized = raw.Replace('\\', '/');
            string fullPng = Path.Combine(resourcesRoot, normalized + ".png");
            Assert.IsTrue(File.Exists(fullPng), "Missing enchant " + kind + " texture: " + fullPng);
        }
    }
}
