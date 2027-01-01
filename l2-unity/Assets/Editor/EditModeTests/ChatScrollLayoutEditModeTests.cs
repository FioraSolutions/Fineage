using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public sealed class ChatScrollLayoutEditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string MessageLabelUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml";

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

        VisualElement content = scrollView.contentContainer;
        Assert.IsNotNull(content);
        Assert.AreEqual(Overflow.Hidden, content.style.overflow.value);
        Assert.AreEqual(0f, content.style.minWidth.value.value, 0.01f);
    }

    [Test]
    public void Apply_left_column_logs_error_when_scroll_view_is_null()
    {
        LogAssert.Expect(LogType.Error, new Regex("ApplyLeftColumn called with null ScrollView"));
        L2InterludeScrollView.ApplyLeftColumn(null);
    }

    [Test]
    public void Interlude_chat_scroll_textures_exist()
    {
        Assert.IsTrue(L2InterludeScrollView.ValidateInterludeTextures(nameof(ChatScrollLayoutEditModeTests)));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarUpResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarUpOverResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarUpOnResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarDownResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarDownOverResource));
        Assert.IsNotNull(Resources.Load<Texture2D>(L2InterludeScrollView.ScrollBarDownOnResource));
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
            L2InterludeScrollView.ChatHostScrollColumnInsetPx,
            L2InterludeScrollView.ChatScrollColumnInsetFromHostPx,
            0.01f);
        string chatScrollBlock = ReadUssBlock(".il-native-chat-scroll {");
        StringAssert.Contains("padding-left: 5px", chatScrollBlock);
    }

    [Test]
    public void System_msg_window_host_has_no_left_padding_so_scrollbars_align_with_chat()
    {
        string block = ReadUssBlock(".system-msg-window {");
        StringAssert.Contains("padding-left: 0", block);
        Assert.IsFalse(block.Contains("padding-left: 4px"));
    }

    [Test]
    public void Message_label_uxml_has_no_inline_styles_and_uses_chat_content_class()
    {
        string labelUxml = File.ReadAllText(MessageLabelUxml);
        Assert.IsFalse(labelUxml.Contains("style=\""), "MessageLabelTemplate must not use inline styles.");
        StringAssert.Contains("class=\"chat-content\"", labelUxml);
    }

    [Test]
    public void Chat_and_system_lines_have_left_padding_and_clipping_in_uss()
    {
        string chatBlock = ReadUssBlock(".chat-window .chat-content {");
        StringAssert.Contains("overflow: hidden", chatBlock);
        StringAssert.Contains("min-width: 0", chatBlock);
        StringAssert.Contains("padding: 1px 4px 1px 4px", chatBlock);

        string sysBlock = ReadUssBlock(".system-msg-line {");
        StringAssert.Contains("overflow: hidden", sysBlock);
        StringAssert.Contains("min-width: 0", sysBlock);
        StringAssert.Contains("padding-left: 4px", sysBlock);
    }

    [Test]
    public void Interlude_scrollbar_thumb_aligns_flush_with_track_and_has_hover_active_states()
    {
        string uss = File.ReadAllText(StyleSheet);
        string draggerBlock = ReadUssBlock(".l2-scroll-view .unity-base-slider__dragger,");
        Assert.IsFalse(draggerBlock.Contains("margin-left: -3px"), "Dragger must not shift 3px left of the track.");
        StringAssert.Contains("left: 0", draggerBlock);
        StringAssert.Contains("margin-left: 0", draggerBlock);
        StringAssert.Contains("Data/UI/Assets/Scrollbar/SliderBar", draggerBlock);

        StringAssert.Contains(".l2-scroll-view .unity-base-slider__dragger:hover", uss);
        StringAssert.Contains(".l2-scroll-view .unity-base-slider__dragger:active", uss);

        // FIN-479: the 10 px top inset belongs to the chat scrollbar only; the text viewport spans the page.
        string chatScrollBlock = ReadUssBlock(".il-native-chat-scroll {");
        StringAssert.Contains("padding-left: 5px", chatScrollBlock);
        string chatScrollerBlock = ReadUssBlock(".il-native-chat .l2-scroll-view--left-column .unity-scroller {");
        StringAssert.Contains("margin-left: 0", chatScrollerBlock);
        StringAssert.Contains("margin-top: 10px", chatScrollerBlock);
        StringAssert.Contains("margin-bottom: 25px", chatScrollerBlock);
        string chatViewportBlock = ReadUssBlock(".il-native-chat .l2-scroll-view .unity-scroll-view__content-viewport {");
        StringAssert.Contains("margin-top: 0", chatViewportBlock);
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

    static string ReadUssBlock(string marker)
    {
        string uss = File.ReadAllText(StyleSheet);
        int blockStart = uss.IndexOf(marker, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(blockStart, 0, $"USS block '{marker}' must exist.");
        int braceOpen = uss.IndexOf('{', blockStart);
        int blockEnd = uss.IndexOf('}', braceOpen);
        Assert.Greater(blockEnd, braceOpen);
        return uss.Substring(braceOpen, blockEnd - braceOpen + 1);
    }
}
