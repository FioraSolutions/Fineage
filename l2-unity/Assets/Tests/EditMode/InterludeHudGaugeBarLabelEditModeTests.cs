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
        StringAssert.Contains("-unity-text-outline-width: 1px;", uss);
        StringAssert.Contains("Legacy UXML gauges (char select, inventory weight)", uss);
        StringAssert.Contains(".il-char-select .bar-label-numbers", uss);
        StringAssert.Contains(".bar-label-numbers {", uss);
        StringAssert.DoesNotContain(".bar-label-numbers:not(", uss,
            "Unity UI Toolkit does not support :not(); HUD gauges use il-hud-gauge-bar-label in code (#2639)");
        StringAssert.Contains(".status-window .il-hud-gauge-bar-label", uss);
    }

    [Test]
    public void StatusWnd_gauges_get_retail_light_overlay_text()
    {
        VisualElement host = new VisualElement();
        host.AddToClassList("status-window");
        Assert.IsTrue(ApplyStatusWnd(host));

        AssertGaugeLabel(host.Q<Label>("CPBar__text"));
        AssertGaugeLabel(host.Q<Label>("HPBar__text"));
        AssertGaugeLabel(host.Q<Label>("MPBar__text"));
        AssertGaugeLabel(host.Q<Label>("EXPBar__text"));
    }

    [Test]
    public void Target_party_and_pet_gauges_share_the_same_overlay_style()
    {
        AssertWindowGaugeLabel("TargetStatusWnd", "barHP__text");
        AssertWindowGaugeLabel("PartyWnd", "PartyStatusWnd0/barCP__text");
        AssertWindowGaugeLabel("PetStatusWnd", "barHP__text");
    }

    [Test]
    public void StatusWnd_root_carries_smallwnd_frame_rail_at_twelve_px_gutter()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(ApplyStatusWnd(host));

        VisualElement rail = host.Q(InterludeSmallWndLeftRail.ElementName);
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

    static bool ApplyStatusWnd(VisualElement host) =>
        InterludeWindowLayout.Apply(host, "StatusWnd");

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