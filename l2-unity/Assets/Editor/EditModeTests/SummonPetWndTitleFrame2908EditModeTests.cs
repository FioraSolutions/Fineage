using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2908 part 1: PetWnd (xdat title sysstring 494) and SummonedWnd (495) carry their title as a sysstring,
/// which the layout export left as an empty root text, so InterludeWindowTitleChrome skipped the FrameBack
/// title bar while the window background (BackTexTop) starts at y=20 — an empty 20px gap above the frame.
/// </summary>
public sealed class SummonPetWndTitleFrame2908EditModeTests
{
    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [TestCase("PetWnd", "Pet Interface")]
    [TestCase("SummonedWnd", "Summon Interface")]
    public void Control_window_builds_the_title_bar_over_the_top_20px(string layout, string title)
    {
        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to lay out");

        VisualElement bar = host.Q(InterludeWindowTitleChrome.TitleBarName);
        Assert.IsNotNull(bar, layout + " has no Interlude title bar — the 0..20 strip above BackTexTop stays empty");
        Assert.AreEqual(0f, bar.style.top.value.value, 0.01f, layout + " title bar must start at y=0");
        Assert.AreEqual(InterludeWindowTitleChrome.TitleBarHeight, bar.style.height.value.value, 0.01f);

        Label label = host.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        Assert.IsNotNull(label, layout + " title label missing");
        Assert.AreEqual(title, label.text, layout + " title must be the xdat title sysstring text");

        Assert.IsNotNull(host.Q(InterludeWindowTitleChrome.CloseButtonName), layout + " close button missing");

        VisualElement body = host.Q(InterludeWindowTitleChrome.BodyName);
        Assert.IsNotNull(body, layout + " body wrapper missing");
        AssertBackgroundPieces(body, layout);

        // Re-applying the layout (plate rebuild / resize) must not collapse or duplicate the pieces.
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to re-lay out");
        AssertBackgroundPieces(body, layout);
        Assert.IsNotNull(host.Q(InterludeWindowTitleChrome.TitleBarName), layout + " lost its title bar on re-apply");
    }

    [TestCase("PetWnd", 494)]
    [TestCase("SummonedWnd", 495)]
    public void Layout_title_is_the_original_xdat_title_sysstring(string layout, int sysstringId)
    {
        string docs = Path.Combine(Application.dataPath, "../docs/ui-original/" + layout + ".json");
        Assert.IsTrue(File.Exists(docs), docs + " missing");
        string json = File.ReadAllText(docs);
        Assert.IsTrue(json.Contains("\"title\": " + sysstringId), layout + " xdat title sysstring changed");

        string tsv = Path.Combine(Application.streamingAssetsPath, "Data/Meta/sysstring-e.tsv");
        string expected = null;
        foreach (string line in File.ReadAllLines(tsv))
        {
            string[] parts = line.Split('\t');
            if (parts.Length >= 2 && parts[0] == sysstringId.ToString())
                expected = parts[1];
        }
        Assert.IsFalse(string.IsNullOrEmpty(expected), "sysstring " + sysstringId + " missing from sysstring-e.tsv");

        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to lay out");
        Label label = host.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        Assert.IsNotNull(label, layout + " title label missing");
        Assert.AreEqual(expected, label.text);
    }

    [TestCase("ChatWnd")]
    [TestCase("DialogBox")]
    [TestCase("MenuWnd")]
    [TestCase("PartyWnd")]
    [TestCase("QuestTreeWnd")]
    [TestCase("StatusWnd")]
    [TestCase("PetStatusWnd")]
    [TestCase("SummonedStatusWnd")]
    [TestCase("TargetStatusWnd")]
    public void Windows_without_an_xdat_title_still_get_no_title_bar(string layout)
    {
        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to lay out");
        Assert.IsNull(host.Q(InterludeWindowTitleChrome.TitleBarName), layout + " must not gain a title bar");
    }

    [TestCase("InventoryWnd", "Inventory")]
    [TestCase("TradeWnd", "Exchange")]
    [TestCase("SystemMenuWnd", "System Menu")]
    [TestCase("MinimapWnd", "Map")]
    [TestCase("TownMapWnd", "Map")]
    public void Already_titled_windows_keep_their_title_bar(string layout, string title)
    {
        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to lay out");
        Label label = host.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        Assert.IsNotNull(label, layout + " lost its title bar");
        Assert.AreEqual(title, label.text);
    }

    /// <summary>
    /// The xdat authors two sibling background pieces both named BackTexTop: the top piece starts at y=20
    /// (right under the 20px title bar) and the lower piece sits below it. Both must exist as separate elements.
    /// </summary>
    static void AssertBackgroundPieces(VisualElement body, string layout)
    {
        float lowerY = layout == "PetWnd" ? 115f : 87f;
        var ys = new List<float>();
        foreach (VisualElement child in body.Children())
        {
            if (child.name == "BackTexTop")
                ys.Add(child.style.top.value.value);
        }
        ys.Sort();
        Assert.AreEqual(2, ys.Count, layout + " must keep both BackTexTop background pieces (top piece at y=20 was collapsed)");
        Assert.AreEqual(InterludeWindowTitleChrome.TitleBarHeight, ys[0], 0.01f,
            layout + ".BackTexTop (back1) must stay at the xdat y=20, right under the title bar");
        Assert.AreEqual(lowerY, ys[1], 0.01f, layout + ".BackTexTop (back2) must stay at its xdat y");
    }
}
