using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public sealed class InterludeHudGaugeBarLabelEditModeTests
{
    const string StyleSheetAssetPath =
        "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void Retail_constants_match_committed_hud_default_text_color()
    {
        Assert.AreEqual("#FFDCDCDC", InterludeHudGaugeBarLabelStyle.RetailTextColorArgb);
        Assert.IsTrue(InterludeHudGaugeBarLabelStyle.IsRetailLightText(InterludeHudGaugeBarLabelStyle.RetailTextColor));
        Assert.IsFalse(InterludeHudGaugeBarLabelStyle.IsRetailLightText(Color.black));
    }

    [Test]
    public void Stylesheet_declares_shared_gauge_label_face()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains("." + InterludeHudGaugeBarLabelStyle.ClassName, uss);
        StringAssert.Contains("color: rgb(220, 220, 220);", uss);
        StringAssert.Contains("text-shadow: 1px 1px 0 rgba(0, 0, 0, 0.95);", uss);
        StringAssert.DoesNotContain(
            ".il-hud-gauge-bar-label,\n.il-native-gauge-text",
            uss.Replace("\r\n", "\n"),
            "native StatusWnd labels must not share the layout gauge rule with 1px outline (#3183)");
        StringAssert.Contains("-unity-text-outline-width: 0;", RuleBody(uss, ".il-hud-gauge-bar-label {"));
        StringAssert.Contains("-unity-text-outline-width: 0;", RuleBody(uss, ".il-native-gauge-text {"));
        StringAssert.Contains("text-shadow: 1px 1px 0 rgba(0, 0, 0, 0.95);", RuleBody(uss, ".il-native-hud-name {"));
        StringAssert.Contains("Legacy UXML gauges (char select, inventory weight)", uss);
        StringAssert.Contains(".il-char-select .bar-label-numbers", uss);
        StringAssert.Contains(".bar-label-numbers {", uss);
        StringAssert.DoesNotContain(".bar-label-numbers:not(", uss,
            "Unity UI Toolkit does not support :not(); HUD gauges use il-hud-gauge-bar-label in code (#2639)");
        StringAssert.DoesNotContain(".status-window .il-hud-gauge-bar-label", uss,
            "Native StatusWnd captions use .il-native-gauge-text; the legacy .status-window gauge rule is dead");
        StringAssert.Contains(".target-window .il-hud-gauge-bar-label", uss);
    }

    [Test]
    public void Native_StatusWnd_gauges_use_the_native_caption_class()
    {
        VisualElement root = InstantiateNativeStatusWnd();

        foreach (string name in new[] { "CPBar__text", "HPBar__text", "MPBar__text", "EXPBar__text" })
        {
            Label label = root.Q<Label>(name);
            Assert.IsNotNull(label, "native StatusWindow.uxml missing " + name);
            Assert.IsTrue(label.ClassListContains("il-native-gauge-text"), name + " must use .il-native-gauge-text");
            Assert.IsFalse(label.ClassListContains(InterludeHudGaugeBarLabelStyle.ClassName),
                name + " must not use the layout-built il-hud-gauge-bar-label");
        }
    }

    [Test]
    public void Target_party_and_pet_gauges_share_the_same_overlay_style()
    {
        AssertWindowGaugeLabel("TargetStatusWnd", "barHP__text");
        AssertWindowGaugeLabel("PartyWnd", "PartyStatusWnd0/barCP__text");
        AssertWindowGaugeLabel("PetStatusWnd", "barHP__text");
    }

    [Test]
    public void Native_StatusWnd_root_carries_smallwnd_frame_rail_at_twelve_px_gutter()
    {
        VisualElement root = InstantiateNativeStatusWnd();
        root.style.width = 176f;
        root.style.height = 84f;
        Assert.IsNotNull(InterludeHudLeftFrameRail.PaintRootGutter(root, "StatusWnd"));

        VisualElement rail = root.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, "StatusWnd must paint InterludeSmallWndLeftRail in the root gutter");
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f);
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f);

        VisualElement band = rail.Q(InterludeSmallWndLeftRail.BandName);
        Assert.IsNotNull(band);
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.TopCapName));
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BottomCapName));
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BodyName));

        Texture2D top = Resources.Load<Texture2D>(InterludeSmallWndLeftRail.TopCapTexturePath);
        Texture2D mid = Resources.Load<Texture2D>(InterludeSmallWndLeftRail.ChromeTexturePath);
        Texture2D bottom = Resources.Load<Texture2D>(InterludeSmallWndLeftRail.BottomCapTexturePath);
        Assert.IsNotNull(top);
        Assert.IsNotNull(mid);
        Assert.IsNotNull(bottom);
    }

    static string RuleBody(string uss, string selector)
    {
        string normalized = uss.Replace("\r\n", "\n");
        int start = normalized.IndexOf(selector, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int end = normalized.IndexOf('}', start);
        return normalized.Substring(start, end - start);
    }

    static VisualElement InstantiateNativeStatusWnd()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/StatusWindow");
        Assert.IsNotNull(uxml, "StatusWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("StatusWnd");
        Assert.IsNotNull(root, "StatusWnd root element");
        return root;
    }

    static void AssertWindowGaugeLabel(string windowName, string labelPath)
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, windowName));

        int slash = labelPath.LastIndexOf('/');
        string leaf = slash >= 0 ? labelPath.Substring(slash + 1) : labelPath;
        VisualElement scope = host;
        if (slash >= 0)
        {
            string parentName = labelPath.Substring(0, slash);
            scope = host.Q(parentName);
            Assert.IsNotNull(scope, windowName + " missing parent " + parentName);
        }

        Label label = scope.Q<Label>(leaf);
        Assert.IsNotNull(label, windowName + " missing " + labelPath);
        AssertGaugeLabel(label);
    }

    static void AssertGaugeLabel(Label label)
    {
        Assert.IsNotNull(label);
        Assert.IsTrue(label.ClassListContains(InterludeHudGaugeBarLabelStyle.ClassName));
        Assert.IsFalse(
            label.ClassListContains("bar-label-numbers"),
            "Layout-built gauge labels must not carry legacy bar-label-numbers (TAHOMABD / letter-spacing)");
        Color color = label.style.color.value;
        Assert.IsTrue(
            InterludeHudGaugeBarLabelStyle.IsRetailLightText(color),
            "Expected retail HUD light gauge text, got rgba(" + color.r + "," + color.g + "," + color.b + ")");
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailOutlineWidthPx,
            label.style.unityTextOutlineWidth.value,
            0.01f);
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailFontSizePx,
            label.style.fontSize.value.value,
            0.01f);
    }
}