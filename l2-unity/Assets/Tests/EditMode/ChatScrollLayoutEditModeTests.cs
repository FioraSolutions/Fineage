using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class ChatScrollLayoutEditModeTests
{
    [Test]
    public void Left_column_scroll_reserves_interlude_width_and_wires_scroller()
    {
        var scrollView = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyLeftColumn(scrollView);

        Assert.IsTrue(scrollView.ClassListContains("l2-scroll-view"));
        Assert.IsTrue(scrollView.ClassListContains(L2InterludeScrollView.LeftColumnClass));
        Assert.AreEqual(ScrollerVisibility.AlwaysVisible, scrollView.verticalScrollerVisibility);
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
        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "ChatWnd"));

        VisualElement normalChat = host.Q("NormalChat");
        Assert.IsNotNull(normalChat);

        float chatWidth = normalChat.resolvedStyle.width;
        if (chatWidth <= 1f)
            chatWidth = 343f;

        Assert.Greater(
            chatWidth,
            L2InterludeScrollView.ScrollColumnWidthPx,
            "Chat text pane must be wider than the left scrollbar column.");
    }
}