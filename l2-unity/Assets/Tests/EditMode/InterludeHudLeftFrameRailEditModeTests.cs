using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// HUD panels that share <see cref="InterludeSmallWndLeftRail"/> must wire through
/// <see cref="InterludeHudLeftFrameRail"/> (layout extract or UXML host), carry the Interlude
/// FrameBack textures, abut the shortcut bar cleanly (504 px, 12 px rail, flush at x = 32 px),
/// and wire dragging cleanly without swallowing errors.
/// </summary>
public sealed class InterludeHudLeftFrameRailEditModeTests
{
    [SetUp]
    public void SetUp() => InterludeWindowLayout.ResetForEditModeTests();

    [Test]
    public void Shared_rail_xdat_catalog_covers_all_seven_interlude_smallwnd_hud_windows()
    {
        CollectionAssert.AreEquivalent(
            new[]
            {
                "StatusWnd",
                "AbnormalStatusWnd",
                "TargetStatusWnd",
                "PartyWnd",
                "PartyWndCompact",
                "PetStatusWnd",
                "SummonedStatusWnd",
            },
            InterludeHudLeftFrameRail.XdatWindowsWithRootGutter,
            "All 7 Interlude unk114==1 SmallWnd HUD layouts in WindowLayouts.json must be covered.");
    }

    // StatusWnd and TargetStatusWnd are native UXML (PaintRootGutter); covered by dedicated native tests.
    static readonly string[] LayoutBuiltWindowsWithRootGutter =
        System.Array.FindAll(
            InterludeHudLeftFrameRail.XdatWindowsWithRootGutter,
            name => name != "StatusWnd" && name != "TargetStatusWnd");

    [TestCaseSource(nameof(LayoutBuiltWindowsWithRootGutter))]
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
    public void Interlude_frame_rail_textures_load_from_resources()
    {
        Assert.IsNotNull(
            Resources.Load<Texture2D>(InterludeSmallWndLeftRail.TopCapTexturePath),
            "Missing top gold cap texture: " + InterludeSmallWndLeftRail.TopCapTexturePath);
        Assert.IsNotNull(
            Resources.Load<Texture2D>(InterludeSmallWndLeftRail.ChromeTexturePath),
            "Missing blue bevel body texture: " + InterludeSmallWndLeftRail.ChromeTexturePath);
        Assert.IsNotNull(
            Resources.Load<Texture2D>(InterludeSmallWndLeftRail.BottomCapTexturePath),
            "Missing bottom gold cap texture: " + InterludeSmallWndLeftRail.BottomCapTexturePath);
    }

    [Test]
    public void Native_TargetStatusWnd_paints_the_shared_root_rail()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(uxml, "TargetWindow.uxml must load from Resources");

        VisualElement target = uxml.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(target, "TargetStatusWnd root element");
        target.style.width = 176f;
        target.style.height = 46f;

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(target, "TargetStatusWnd");
        Assert.IsNotNull(rail, "TargetStatusWnd rail must attach");
        AssertSharedRail(target, "TargetStatusWnd");
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f);
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f);
    }

    [Test]
    public void Native_StatusWnd_paints_the_shared_root_rail()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/StatusWindow");
        Assert.IsNotNull(uxml, "StatusWindow.uxml must load from Resources");

        VisualElement status = uxml.Instantiate().Q("StatusWnd");
        Assert.IsNotNull(status, "StatusWnd root element");
        status.style.width = 176f;
        status.style.height = 84f;

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(status, "StatusWnd");
        Assert.IsNotNull(rail, "StatusWnd rail must attach");
        AssertSharedRail(status, "StatusWnd");
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f, "StatusWnd rail starts at the window edge");
        Assert.AreEqual(
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            rail.style.width.value.value,
            0.01f,
            "StatusWnd rail width");
    }

    [Test]
    public void MenuWnd_paints_the_shared_root_rail_and_wires_drag_handle()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/MenuWindow");
        Assert.IsNotNull(uxml, "MenuWindow.uxml must load from Resources");

        VisualElement tree = uxml.Instantiate();
        VisualElement menu = tree.Q("MenuWindow");
        Assert.IsNotNull(menu, "MenuWindow root element");
        menu.style.width = InterludeHudLeftFrameRail.MenuWndWidthPx;
        menu.style.height = InterludeHudLeftFrameRail.MenuWndHeightPx;

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(menu, InterludeHudLeftFrameRail.MenuWndContext);
        Assert.IsNotNull(rail, "MenuWnd rail must attach");
        AssertSharedRail(menu, "MenuWnd");

        DragManipulator drag = InterludeHudLeftFrameRail.WireDragHandle(menu, menu, InterludeHudLeftFrameRail.MenuWndContext);
        Assert.IsNotNull(drag, "MenuWnd must wire DragManipulator");
        Assert.AreSame(menu, drag.target, "MenuWnd drag handle targets the window root");

        string ussPath = Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss");
        string uss = File.ReadAllText(ussPath);
        AssertCssPx(uss, ".menu-window", "width", InterludeHudLeftFrameRail.MenuWndWidthPx);
        AssertCssPx(uss, ".menu-window", "height", InterludeHudLeftFrameRail.MenuWndHeightPx);
    }

    [Test]
    public void Horizontal_shortcut_drag_gutter_uses_the_shared_edge_rail_and_wires_drag()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Skillbar/SkillBarHorizontal");
        Assert.IsNotNull(uxml, "SkillBarHorizontal.uxml must load from Resources");

        VisualElement tree = uxml.Instantiate();
        VisualElement bar = tree.Q("SkillBar1");
        VisualElement drag = tree.Q("DragArea");
        Assert.IsNotNull(bar, "SkillBar1 root element");
        Assert.IsNotNull(drag, "SkillBarHorizontal DragArea element");
        Assert.IsTrue(
            bar.ClassListContains("skillbar-horizontal"),
            "SkillBar1 must carry skillbar-horizontal for retail ShortcutWndHorizontal width");

        InterludeHudLeftFrameRail.ApplyShortcutWndHorizontalRootLayout(bar);
        Assert.AreEqual(
            InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx,
            bar.style.minWidth.value.value,
            0.01f,
            "SkillBar1 min-width must match retail ShortcutWndHorizontal (504 px)");

        drag.style.width = InterludeSmallWndLeftRail.StandardGutterWidthPx;
        drag.style.height = 46f;

        Assert.IsTrue(
            InterludeHudLeftFrameRail.PaintEdgeHost(drag, nameof(Horizontal_shortcut_drag_gutter_uses_the_shared_edge_rail_and_wires_drag)),
            "drag gutter must accept the shared rail");

        AssertSharedRail(drag, "ShortcutWnd drag gutter");
        Assert.AreEqual(
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            drag.Q(InterludeSmallWndLeftRail.ElementName).style.width.value.value,
            0.01f,
            "ShortcutWnd rail width must match 12 px StandardGutterWidthPx");

        DragManipulator manipulator = InterludeHudLeftFrameRail.WireDragHandle(drag, bar, "SkillBarHorizontal");
        Assert.IsNotNull(manipulator, "SkillBarHorizontal must wire DragManipulator");
        Assert.AreSame(drag, manipulator.target, "SkillBarHorizontal drag handle targets DragArea");
    }

    [Test]
    public void Horizontal_shortcut_uss_eliminates_gap_between_left_rail_arrows_and_slots()
    {
        string ussPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/UI/_Elements/L2StyleSheet.uss");
        Assert.IsTrue(File.Exists(ussPath), "L2StyleSheet.uss must exist");
        string uss = File.ReadAllText(ussPath);

        AssertCssPx(uss, ".skillbar-window", "width", InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx);
        AssertCssPx(uss, ".skillbar-window", "height", InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx);
        AssertCssPx(uss, ".skillbar-horizontal", "width", InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx);
        AssertCssPx(uss, ".skillbar-horizontal", "height", InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx);
        AssertCssPx(uss, ".skillbar-drag", "width", InterludeSmallWndLeftRail.StandardGutterWidthPx);
        AssertCssPx(uss, ".il-shortcut-back-h", "left", InterludeSmallWndLeftRail.StandardGutterWidthPx);
        AssertCssPx(uss, ".il-shortcut-back-h", "width", 492f);
        AssertCssPx(uss, ".il-shortcut-left-spacer-h", "width", InterludeHudLeftFrameRail.ShortcutWndFirstSlotXPx);
        AssertCssPx(uss, ".il-shortcut-slots-h", "width", 453f);
        AssertCssPx(uss, ".il-shortcut-right-controls-h", "width", 19f);

        Assert.AreEqual(
            InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx,
            InterludeHudLeftFrameRail.ShortcutWndFirstSlotXPx + 453f + 19f,
            0.01f,
            "32 px left area + 453 px 3 slot groups + 19 px right area must total 504 px");
    }

    [Test]
    public void Missing_host_or_drag_target_logs_error_loudly()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"Null root host.*MissingMenu"));
        Assert.IsNull(InterludeHudLeftFrameRail.PaintRootGutter(null, "MissingMenu"));

        LogAssert.Expect(LogType.Error, new Regex(@"Cannot wire drag handle.*MissingDrag"));
        Assert.IsNull(InterludeHudLeftFrameRail.WireDragHandle(null, new VisualElement(), "MissingDrag"));
    }

    static bool ApplyLayout(VisualElement host, string windowName) =>
        InterludeWindowLayout.Apply(host, windowName);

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

    static void AssertCssPx(string uss, string selector, string property, float expectedPx)
    {
        Match block = Regex.Match(
            uss,
            Regex.Escape(selector) + @"\s*\{([^}]*)\}",
            RegexOptions.Singleline);
        Assert.IsTrue(block.Success, "Missing USS rule for " + selector);

        Match prop = Regex.Match(
            block.Groups[1].Value,
            @"(?:^|[\s;])" + Regex.Escape(property) + @"\s*:\s*([0-9.]+)px\s*;");
        Assert.IsTrue(prop.Success, "Missing " + property + " in " + selector);

        float actual = float.Parse(prop.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(expectedPx, actual, 0.01f, selector + " " + property);
    }
}
