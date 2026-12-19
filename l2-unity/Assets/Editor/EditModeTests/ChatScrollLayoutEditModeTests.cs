using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class ChatScrollLayoutEditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    [Test]
    public void Left_column_scroll_reserves_interlude_width_and_wires_scroller()
    {
        var scrollView = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyLeftColumn(scrollView);

        Assert.IsTrue(scrollView.ClassListContains("l2-scroll-view"));
        Assert.IsTrue(scrollView.ClassListContains(L2InterludeScrollView.LeftColumnClass));
        Assert.AreEqual(ScrollerVisibility.Auto, scrollView.verticalScrollerVisibility);
        Assert.AreEqual(ScrollerVisibility.Hidden, scrollView.horizontalScrollerVisibility);

        Assert.IsTrue(L2InterludeScrollView.TryGetVerticalScroller(scrollView, out Scroller scroller));
        Assert.IsNotNull(scroller);
        Assert.AreEqual(L2InterludeScrollView.ScrollColumnWidthPx, 22f, 0.01f);

        VisualElement viewport = scrollView.contentViewport;
        Assert.IsNotNull(viewport);
        Assert.AreEqual(Overflow.Hidden, viewport.style.overflow.value);
    }

    [Test]
    public void Interlude_chat_scroll_textures_exist()
    {
        Assert.IsTrue(L2InterludeScrollView.ValidateInterludeTextures(nameof(ChatScrollLayoutEditModeTests)));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarUpResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarDownResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarThumbResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarTrackResource));
    }

    [Test]
    public void Chat_tab_area_width_from_xdat_exceeds_scroll_column()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        Assert.IsTrue(
            InterludeWindowLayout.TryControlRect("ChatWnd", "NormalChat", out _, out _, out float chatWidth, out _),
            "NormalChat rect must resolve from extracted ChatWnd layout.");

        Assert.Greater(
            chatWidth,
            L2InterludeScrollView.ScrollColumnWidthPx,
            "Chat text pane must be wider than the left scrollbar column.");
    }

    [Test]
    public void Right_column_scroll_keeps_vertical_scroller_always_visible()
    {
        var scrollView = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyRightColumn(scrollView);
        Assert.AreEqual(ScrollerVisibility.AlwaysVisible, scrollView.verticalScrollerVisibility);
    }

    [Test]
    public void Chat_scroll_column_inset_matches_interlude_scroller_margin()
    {
        Assert.AreEqual(
            L2InterludeScrollView.ScrollerMarginLeftPx,
            L2InterludeScrollView.ChatScrollColumnInsetFromHostPx,
            0.01f);
    }

    [Test]
    public void System_msg_window_host_has_no_left_padding_so_scrollbars_align_with_chat()
    {
        string uss = File.ReadAllText(StyleSheet);
        int blockStart = uss.IndexOf(".system-msg-window {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(blockStart, 0, "system-msg-window USS block must exist.");
        int blockEnd = uss.IndexOf('}', blockStart);
        Assert.Greater(blockEnd, blockStart);
        string block = uss.Substring(blockStart, blockEnd - blockStart);
        StringAssert.Contains("padding-left: 0", block);
        Assert.IsFalse(block.Contains("padding-left: 4px"));
    }

    [Test]
    public void Left_column_uses_row_reverse_and_right_column_uses_row()
    {
        var left = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyLeftColumn(left);
        VisualElement leftContainer = left.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
        Assert.IsNotNull(leftContainer);
        Assert.AreEqual(FlexDirection.RowReverse, leftContainer.style.flexDirection.value);

        var right = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyRightColumn(right);
        Assert.IsTrue(right.ClassListContains(L2InterludeScrollView.RightColumnClass));
        VisualElement rightContainer = right.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
        Assert.IsNotNull(rightContainer);
        Assert.AreEqual(FlexDirection.Row, rightContainer.style.flexDirection.value);
    }

    [Test]
    public void ChatWnd_places_hammer_and_english_ime_on_input_row()
    {
        var root = new VisualElement { name = "ChatWnd" };
        var filter = new VisualElement { name = "ChatFilterBtn" };
        var lang = new VisualElement { name = "LanguageTexture" };
        var partyMatch = new VisualElement { name = "PartyMatchingBtn" };
        root.Add(filter);
        root.Add(lang);
        root.Add(partyMatch);

        ChatWindow.ApplyInterludeChatChrome(root);

        Assert.AreEqual(5f, filter.style.left.value.value, 0.01f);
        Assert.AreEqual(5f, filter.style.bottom.value.value, 0.01f);
        Assert.AreEqual(24f, lang.style.left.value.value, 0.01f);
        Assert.AreEqual(5f, lang.style.bottom.value.value, 0.01f);
        Assert.AreEqual(DisplayStyle.None, partyMatch.style.display.value);
    }
}
