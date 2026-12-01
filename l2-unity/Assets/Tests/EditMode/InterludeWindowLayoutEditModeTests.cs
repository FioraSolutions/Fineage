using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// The runtime layout asset places controls from the extracted window documents.
/// </summary>
public sealed class InterludeWindowLayoutEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void Status_bars_match_extracted_rects()
    {
        LogAssert.Expect(LogType.Error, new Regex("StatusWnd_LevelTextBox.*fontType 6"));
        LogAssert.Expect(LogType.Error, new Regex("UserName.*height"));
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "StatusWnd"));
        Assert.AreEqual(176f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(84f, host.style.height.value.value, 0.01f);
        Assert.AreEqual(0f, host.style.left.value.value, 0.01f);
        Assert.AreEqual(0f, host.style.top.value.value, 0.01f);

        ExpectRect(host, "CPBar", 16f, 27f, 150f, 12f);
        ExpectRect(host, "HPBar", 16f, 41f, 150f, 12f);
        ExpectRect(host, "MPBar", 16f, 55f, 150f, 12f);
        ExpectRect(host, "EXPBar", 16f, 69f, 150f, 12f);
        ExpectRect(host, "StatusWndRightTex", 168f, 0f, 4f, 84f);
        Assert.IsNotNull(host.Q("CPBar__fill"));
        Assert.IsNotNull(host.Q("StatusWnd_LevelTextBox"));
    }

    [Test]
    public void Abnormal_status_is_at_x_176()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "AbnormalStatusWnd"));
        Assert.AreEqual(176f, host.style.left.value.value, 0.01f);
        Assert.AreEqual(0f, host.style.top.value.value, 0.01f);
        ExpectRect(host, "StatusIcon", 12f, 0f, 26f, 26f);
    }

    [Test]
    public void Target_hp_bar_and_close_match_extracted_rects()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TargetStatusWnd"));
        Assert.AreEqual(176f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(46f, host.style.height.value.value, 0.01f);
        Assert.AreEqual(LengthUnit.Percent, host.style.left.value.unit);
        ExpectRect(host, "barHP", 16f, 26f, 150f, 6f);
        ExpectRect(host, "barMP", 16f, 33f, 150f, 6f);
        ExpectRect(host, "btnClose", 151f, 6f, 15f, 15f);

        // BackTex3 is 19×46 Tile of a padded 32×64 UTX — must crop 1:1, not StretchToFill
        // (same class as MapBack / FrameBack: stretch hides the right silver/gold edge).
        VisualElement back3 = host.Q("BackTex3");
        Assert.IsNotNull(back3, "BackTex3 right plate cap");
        ExpectRect(host, "BackTex3", 156f, 0f, 19f, 46f);
        Texture2D back3Tex = back3.style.backgroundImage.value.texture;
        Assert.IsNotNull(back3Tex, "BackTex3 must stamp SmallWindow_Back3_ex");
        if (back3Tex.width > 19f || back3Tex.height > 46f)
        {
            BackgroundSize bg = back3.style.backgroundSize.value;
            Assert.AreEqual(back3Tex.width, bg.x.value, 0.01f);
            Assert.AreEqual(back3Tex.height, bg.y.value, 0.01f);
            Assert.AreEqual(ScaleMode.ScaleAndCrop, back3.style.unityBackgroundScaleMode.value);
        }
    }

    [Test]
    public void Target_left_frame_rail_is_the_blue_window_chrome()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TargetStatusWnd"));

        VisualElement back = host.Q("BackTex");
        Assert.IsNotNull(back, "BackTex plate group");
        VisualElement rail = back.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, "the 12 px gutter left of BackTex must carry the frame rail");

        // The xdat authors the plate at x = 12; the rail fills exactly that gutter, inside the window.
        Assert.AreEqual(-12f, rail.style.left.value.value, 0.01f, "rail left in plate space");
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f, "rail width");
        Assert.AreEqual(46f, rail.style.height.value.value, 0.01f, "rail height");

        // The rail is the frame chrome (blue bevel band), not the plate's right end cap: BackTex3 has
        // the gold expand chevron baked in, so reusing it painted a second chevron into the gutter.
        VisualElement band = rail.Q(InterludeSmallWndLeftRail.BandName);
        Assert.IsNotNull(band, "rail must carry the chrome band");
        Texture railTexture = band.style.backgroundImage.value.texture;
        Assert.IsNotNull(railTexture, "rail band must be painted from an Interlude texture");
        Assert.AreNotEqual(back.Q("BackTex3").style.backgroundImage.value.texture, railTexture,
            "the rail must not reuse the end cap that has the chevron baked in");

        // Laid vertically: a -90° rotation puts the chrome's authored top edge on the window's left edge.
        Assert.AreEqual(-90f, band.style.rotate.value.angle.value, 0.01f, "band rotation");

        // The expanded plate carries the same rail so the edge holds at 126 px.
        VisualElement expanded = host.Q("BackExpTex");
        Assert.IsNotNull(expanded, "BackExpTex plate group");
        VisualElement expandedRail = expanded.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(expandedRail, "expanded plate must carry the left rail too");
        Assert.AreEqual(126f, expandedRail.style.height.value.value, 0.01f, "expanded rail height");
    }

    [Test]
    public void Chat_tabs_are_64_by_23_and_edit_box_matches()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "ChatWnd"));
        Assert.AreEqual(348f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(187f, host.style.height.value.value, 0.01f);
        VisualElement all = host.Q("ChatTabCtrl_NormalChat");
        Assert.IsNotNull(all);
        Assert.AreEqual(64f, all.style.width.value.value, 0.01f);
        Assert.AreEqual(23f, all.style.height.value.value, 0.01f);
        Assert.AreEqual("All", ((Button)all).text);
        Assert.AreEqual("+Trade", ((Button)host.Q("ChatTabCtrl_TradeChat")).text);
        Assert.AreEqual("#Party", ((Button)host.Q("ChatTabCtrl_PartyChat")).text);
        Assert.AreEqual("@Clan", ((Button)host.Q("ChatTabCtrl_ClanChat")).text);
        Assert.AreEqual("$Alliance", ((Button)host.Q("ChatTabCtrl_AllyChat")).text);
        ExpectRect(host, "ChatEditBox", 39f, 165f, 303f, 16f);
    }

    [Test]
    public void Radar_is_102_square_at_the_top_right()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "RadarContainerWnd"));
        Assert.AreEqual(102f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(102f, host.style.height.value.value, 0.01f);
        Assert.AreEqual(0f, host.style.right.value.value, 0.01f);
        Assert.AreEqual(0f, host.style.top.value.value, 0.01f);
        ExpectRect(host, "Radar", 0f, 0f, 102f, 102f);
    }

    [Test]
    public void Lobby_menu_buttons_match_extracted_rects()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "NCLobbyFunctionWnd"));
        Assert.AreEqual(120f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(138f, host.style.height.value.value, 0.01f);
        Assert.AreEqual(34f, host.style.right.value.value, 0.01f);
        Assert.AreEqual(10f, host.style.bottom.value.value, 0.01f);
        ExpectRect(host, "btnCreate", 13f, 20f, 96f, 23f);
        ExpectRect(host, "btnDelete", 13f, 45f, 96f, 23f);
        ExpectRect(host, "btnReLogin", 13f, 95f, 96f, 23f);

        VisualElement start = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(start, "NCLobbyStartWnd"));
        Assert.AreEqual(140f, start.style.width.value.value, 0.01f);
        Assert.AreEqual(49f, start.style.height.value.value, 0.01f);
        Assert.AreEqual(10f, start.style.bottom.value.value, 0.01f);
        ExpectRect(start, "btnStart", 13f, 10f, 116f, 31f);

        VisualElement card = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(card, "NCLobbyWnd_CharInfo"));
        Assert.AreEqual(24f, card.style.left.value.value, 0.01f);
        Assert.AreEqual(27f, card.style.top.value.value, 0.01f);
        Assert.AreEqual(256f, card.style.width.value.value, 0.01f);
        Assert.AreEqual(108f, card.style.height.value.value, 0.01f);
        ExpectRect(card, "HPBar", 35f, 55f, 85f, 12f);
        ExpectRect(card, "MPBar", 35f, 69f, 85f, 12f);
        ExpectRect(card, "EXPBar", 35f, 83f, 206f, 12f);
    }

    [Test]
    public void Login_windows_match_extracted_anchors()
    {
        // LoginLogoWnd, NCAuthWnd, and NCLoginFunctionWnd come from the nwindow dump.
        VisualElement auth = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(auth, "NCAuthWnd"));
        Assert.AreEqual(256f, auth.style.width.value.value, 0.01f);
        Assert.AreEqual(108f, auth.style.height.value.value, 0.01f);
        ExpectRect(auth, "IDInput", 84f, 20f, 128f, 17f);
        ExpectRect(auth, "PasswordInput", 84f, 42f, 128f, 17f);
        ExpectRect(auth, "LoginButton", 31f, 72f, 96f, 23f);
        ExpectRect(auth, "ExitButton", 131f, 72f, 96f, 23f);

        VisualElement menu = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(menu, "NCLoginFunctionWnd"));
        Assert.AreEqual(120f, menu.style.width.value.value, 0.01f);
        Assert.AreEqual(138f, menu.style.height.value.value, 0.01f);
        Assert.AreEqual(34f, menu.style.right.value.value, 0.01f);
        Assert.AreEqual(62f, menu.style.bottom.value.value, 0.01f);
        ExpectRect(menu, "NewAccountButton", 13f, 8f, 96f, 23f);
        ExpectRect(menu, "ReplayButton", 13f, 107f, 96f, 23f);

        VisualElement logo = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(logo, "LoginLogoWnd"));
        Assert.AreEqual(256f, logo.style.width.value.value, 0.01f);
        Assert.AreEqual(256f, logo.style.height.value.value, 0.01f);
        Assert.AreEqual(50f, logo.style.top.value.value, 0.01f);
    }

    [Test]
    public void Minimap_viewport_matches_extracted_rect()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "MinimapWnd"));
        Assert.AreEqual(334f, host.style.width.value.value, 0.01f);
        // FrameBack overlays the xdat top — host stays 413, title is not an extra band.
        Assert.AreEqual(413f, host.style.height.value.value, 0.01f);

        VisualElement body = host.Q(InterludeWindowTitleChrome.BodyName);
        Assert.IsNotNull(body, "MinimapWnd must host MapBack under FrameBack title chrome");
        Assert.AreEqual(0f, body.style.top.value.value, 0.01f);
        Assert.IsNotNull(host.Q(InterludeWindowTitleChrome.TitleBarName));
        Assert.IsNotNull(host.Q(InterludeWindowTitleChrome.TitleLabelName));
        Assert.AreEqual("Map", host.Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text);
        // Semi-transparent wash under Find row (first body child — buttons stay visible above).
        VisualElement fill = body.Q(InterludeWindowTitleChrome.ChromeFillName);
        Assert.IsNotNull(fill, "MinimapWnd must fill MapBack black above the Minimap hole");
        Assert.AreEqual(0, body.IndexOf(fill), "chrome fill must sit behind Find / World Info");
        Assert.AreEqual(InterludeWindowTitleChrome.TitleBarHeight, fill.style.top.value.value, 0.01f);
        Assert.AreEqual(
            InterludeWindowTitleChrome.MapBackChromeBottom - InterludeWindowTitleChrome.TitleBarHeight,
            fill.style.height.value.value,
            0.01f);
        Assert.IsNotNull(host.Q<Button>("Pursuit"), "Find must stay visible above chrome fill");
        Assert.IsNotNull(host.Q<Button>("OpenGuideWnd"), "World Info must stay visible above chrome fill");
        VisualElement footer = body.Q(InterludeWindowTitleChrome.FooterFillName);
        Assert.IsNotNull(footer, "MinimapWnd must paint opaque footer under bottom buttons");
        Assert.AreEqual(InterludeWindowTitleChrome.MapBackFooterTop, footer.style.top.value.value, 0.01f);
        Assert.IsNotNull(body.style.backgroundImage.value, "MinimapWnd body must paint MapBack");

        ExpectRect(host, "Minimap", 3f, 51f, 328f, 328f);
        ExpectRect(host, "MyLocButton", 10f, 385f, 76f, 23f);
        ExpectRect(host, "PartyLocButton", 90f, 385f, 76f, 23f);
        ExpectRect(host, "txtGameTime", 32f, 69f, 43f, 12f);
        ExpectRect(host, "txtSSQ", 24f, 349f, 51f, 12f);
        ExpectRect(host, "txtColonSSQ", 77f, 349f, 10f, 12f);
        ExpectRect(host, "txtCurLoc", 24f, 365f, 63f, 12f);
        ExpectRect(host, "txtColonCurLoc", 89f, 365f, 10f, 12f);
        Button find = host.Q<Button>("Pursuit");
        Assert.IsNotNull(find);
        Assert.AreEqual(0f, find.style.minWidth.value.value, 0.01f);
        Assert.AreEqual(47f, find.style.maxWidth.value.value, 0.01f);
        // xdat omits button fontColor; theme dark-on-dark is wrong — Interlude HUD grey.
        Assert.AreEqual(0.863f, find.style.color.value.r, 0.02f);
        Assert.AreEqual(0.863f, find.style.color.value.g, 0.02f);
        Assert.AreEqual(0.863f, find.style.color.value.b, 0.02f);

        // btn1_normal / smallbutton1 are padded 128×32 UTX faces — Normal 1:1, not StretchToFill.
        Button myLoc = host.Q<Button>("MyLocButton");
        Assert.IsNotNull(myLoc);
        Texture2D btnTex = myLoc.style.backgroundImage.value.texture;
        Assert.IsNotNull(btnTex, "MyLocButton must stamp btn1_normal");
        if (btnTex.width > 76f || btnTex.height > 23f)
        {
            BackgroundSize btnSize = myLoc.style.backgroundSize.value;
            Assert.AreEqual(btnTex.width, btnSize.x.value, 0.01f);
            Assert.AreEqual(btnTex.height, btnSize.y.value, 0.01f);
            Assert.AreEqual(Overflow.Hidden, myLoc.style.overflow.value);
        }

        if (find.style.backgroundImage.value.texture != null
            && (find.style.backgroundImage.value.texture.width > 47f
                || find.style.backgroundImage.value.texture.height > 21f))
        {
            BackgroundSize findSize = find.style.backgroundSize.value;
            Assert.AreEqual(find.style.backgroundImage.value.texture.width, findSize.x.value, 0.01f);
            Assert.AreEqual(find.style.backgroundImage.value.texture.height, findSize.y.value, 0.01f);
        }

        Label quest = host.Q<Label>("txtSSQ");
        Assert.IsNotNull(quest);
        Assert.AreEqual(Overflow.Visible, quest.style.overflow.value);
        Assert.AreEqual(0f, quest.style.paddingLeft.value.value, 0.01f);
        Assert.AreEqual(StyleKeyword.Null, quest.style.maxWidth.keyword);

        Texture2D mapBack = body.style.backgroundImage.value.texture;
        Assert.IsNotNull(mapBack);
        if (mapBack.width > 334f || mapBack.height > 413f)
        {
            BackgroundSize bgSize = body.style.backgroundSize.value;
            Assert.AreEqual(mapBack.width, bgSize.x.value, 0.01f);
            Assert.AreEqual(mapBack.height, bgSize.y.value, 0.01f);
        }
    }

    [Test]
    public void Missing_window_is_rejected()
    {
        LogAssert.Expect(LogType.Error, new Regex("LoginWnd"));
        VisualElement host = new VisualElement();
        Assert.IsFalse(InterludeWindowLayout.Apply(host, "LoginWnd"));
    }

    static void ExpectRect(VisualElement host, string name, float left, float top, float width, float height)
    {
        VisualElement element = host.Q(name);
        Assert.IsNotNull(element, name);
        Assert.AreEqual(left, element.style.left.value.value, 0.01f, name + " left");
        Assert.AreEqual(top, element.style.top.value.value, 0.01f, name + " top");
        Assert.AreEqual(width, element.style.width.value.value, 0.01f, name + " width");
        Assert.AreEqual(height, element.style.height.value.value, 0.01f, name + " height");
    }
}
