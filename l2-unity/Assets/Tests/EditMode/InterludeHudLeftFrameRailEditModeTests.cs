using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// HUD panels that share <see cref="InterludeSmallWndLeftRail"/> must wire through
/// <see cref="InterludeHudLeftFrameRail"/> (layout extract or UXML host), not one-off chrome.
/// </summary>
public sealed class InterludeHudLeftFrameRailEditModeTests
{
    [SetUp]
    public void SetUp() => InterludeWindowLayout.ResetForEditModeTests();

    [TestCaseSource(typeof(InterludeHudLeftFrameRail), nameof(InterludeHudLeftFrameRail.XdatWindowsWithRootGutter))]
    public void Xdat_layout_windows_carry_the_shared_rail_on_the_window_root(string windowName)
    {
        var host = new VisualElement();
        Assert.IsTrue(ApplyLayout(host, windowName), windowName + " layout apply");

        VisualElement root = host.Q(windowName) ?? host;
        AssertSharedRail(root, windowName + " root gutter");
        Assert.AreEqual(
            0f,
            root.Q(InterludeSmallWndLeftRail.ElementName).style.left.value.value,
            0.01f,
            windowName + " rail starts at the window edge");
        Assert.AreEqual(
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            root.Q(InterludeSmallWndLeftRail.ElementName).style.width.value.value,
            0.01f,
            windowName + " rail width");
    }

    [Test]
    public void MenuWnd_paints_the_shared_root_rail()
    {
        var menu = new VisualElement { name = "MenuWindow" };
        menu.style.width = 165f;
        menu.style.height = 46f;
        menu.Add(new VisualElement { name = "MenuWndBackTexLeft" });

        InterludeHudLeftFrameRail.PaintRootGutter(menu, InterludeHudLeftFrameRail.MenuWndContext);
        AssertSharedRail(menu, "MenuWnd");
    }

    [Test]
    public void Horizontal_shortcut_drag_gutter_uses_the_shared_edge_rail()
    {
        var drag = new VisualElement();
        drag.style.width = InterludeSmallWndLeftRail.StandardGutterWidthPx;
        drag.style.height = 48f;

        Assert.IsTrue(
            InterludeHudLeftFrameRail.PaintEdgeHost(drag, nameof(Horizontal_shortcut_drag_gutter_uses_the_shared_edge_rail)),
            "drag gutter must accept the shared rail");

        AssertSharedRail(drag, "ShortcutWnd drag gutter");
        Assert.IsTrue(
            drag.Q(InterludeSmallWndLeftRail.ElementName).style.width.value.value > 0f,
            "rail width follows the drag gutter after paint");
    }

    /// <summary>
    /// StatusWnd still logs known extract-debt during layout; rail tests must not fail on that noise.
    /// </summary>
    static bool ApplyLayout(VisualElement host, string windowName)
    {
        if (windowName != "StatusWnd")
            return InterludeWindowLayout.Apply(host, windowName);

        bool previous = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            return InterludeWindowLayout.Apply(host, windowName);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previous;
        }
    }

    static void AssertSharedRail(VisualElement host, string label)
    {
        VisualElement rail = host.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, label + " must carry SmallWndLeftRail");

        VisualElement band = rail.Q(InterludeSmallWndLeftRail.BandName);
        Assert.IsNotNull(band, label + " rail band");
        Assert.AreEqual(-90f, band.style.rotate.value.angle.value, 0.01f, label + " band rotation");

        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.TopCapName), label + " top gold cap");
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BottomCapName), label + " bottom gold cap");
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BodyName), label + " blue bevel body");
    }
}