using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3006 — summon and party HUD name captions stay out of the 12 px frame gutter, use the retail HUD
/// face, and keep compact summon plates (176×46) with 16 px abnormal tray faces.
/// </summary>
public sealed class SummonPartyHudName3006EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void PetStatus_plate_at_origin_keeps_PetName_outside_frame_gutter_with_retail_style()
    {
        VisualElement plate = SummonPlate("PetStatusWnd");
        AssertSharedRail(plate, "PetStatusWnd");
        AssertHudName(plate.Q<Label>("PetName"), "PetStatusWnd.PetName", 16f);
    }

    [Test]
    public void Servitor_plate_at_origin_matches_PetName_layout_and_style()
    {
        VisualElement plate = SummonPlate("SummonedStatusWnd");
        AssertSharedRail(plate, "SummonedStatusWnd");
        AssertHudName(plate.Q<Label>("PetName"), "SummonedStatusWnd.PetName", 16f);
    }

    [Test]
    public void PartyWnd_PlayerName_stays_right_of_frame_gutter_and_class_icon_band()
    {
        var host = new VisualElement();
        host.AddToClassList("party-window");
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "PartyWnd"));

        VisualElement row = host.Q("PartyStatusWnd0");
        Assert.IsNotNull(row);
        row.style.width = 164f;
        Label playerName = row.Q<Label>("PlayerName");
        Assert.IsNotNull(playerName);

        float nameLeft = playerName.style.left.value.value;
        Assert.GreaterOrEqual(
            nameLeft,
            InterludeSmallWndLeftRail.StandardGutterWidthPx + 1f,
            "party caption must not sit inside the 12 px gutter");
        Assert.AreEqual(InterludePartyPlayerNameLayout.PlayerNameLeftPx, nameLeft, 0.01f);

        AssertHudNameReadability(playerName, "PartyWnd.PlayerName");
    }

    [Test]
    public void Summon_host_matches_retail_176_by_46_and_stylesheet_pins_16px_tray_icons()
    {
        Assert.IsTrue(InterludeWindowLayout.TryWindowSize("PetStatusWnd", out float w, out float h));
        Assert.AreEqual(176f, w);
        Assert.AreEqual(46f, h);

        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".pet-status-window .pet-status-icon", uss);
        StringAssert.Contains("width: 16px", RuleBody(uss, ".pet-status-window .pet-status-icon {"));
    }

    static VisualElement SummonPlate(string layoutName)
    {
        var plate = new VisualElement();
        plate.style.width = 176f;
        plate.style.height = 46f;
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, layoutName), layoutName + " layout");
        return plate;
    }

    static void AssertSharedRail(VisualElement plate, string context)
    {
        VisualElement rail = plate.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, context + " must paint the shared left frame rail");
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f, context + " rail left");
        Assert.AreEqual(
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            rail.style.width.value.value,
            0.01f,
            context + " rail width");
    }

    static void AssertHudName(Label name, string context, float expectedLeft)
    {
        Assert.IsNotNull(name, context);
        Assert.AreEqual(expectedLeft, name.style.left.value.value, 0.01f, context + " left edge");
        Assert.GreaterOrEqual(
            name.style.left.value.value,
            InterludeSummonStatusNameLayout.MinCaptionLeftPx,
            context + " must stay at or past the plate content column");
        AssertHudNameReadability(name, context);
    }

    static void AssertHudNameReadability(Label name, string context)
    {
        Assert.IsTrue(name.ClassListContains(InterludeHudNameStyle.ClassName), context + " USS class");
        Assert.IsTrue(InterludeHudNameStyle.IsRetailLightText(name.style.color.value), context + " retail light text");
        Assert.AreEqual(WhiteSpace.NoWrap, name.style.whiteSpace.value, context + " single line");
        Assert.AreEqual(Overflow.Hidden, name.style.overflow.value, context + " clip overflow");
    }

    static string RuleBody(string uss, string selector)
    {
        int start = uss.IndexOf(selector, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS selector: " + selector);
        int open = uss.IndexOf('{', start);
        int close = uss.IndexOf('}', open);
        return uss.Substring(open, close - open + 1);
    }
}