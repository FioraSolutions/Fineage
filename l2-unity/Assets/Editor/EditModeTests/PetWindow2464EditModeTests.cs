using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine.UIElements;

/// <summary>
/// #2464: talking to the own pet / servitor opens the Interlude control window (PetWnd / SummonedWnd).
/// Pins the retail layout extracted from interface.xdat and the talk rule from Mobius PetAction / SummonAction.
/// </summary>
public sealed class PetWindow2464EditModeTests
{
    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void PetWnd_and_SummonedWnd_resolve_the_retail_rects()
    {
        Assert.IsTrue(InterludeWindowLayout.TryWindowSize("PetWnd", out float pw, out float ph),
            "PetWnd is missing from WindowLayouts.json");
        Assert.AreEqual(256f, pw);
        Assert.AreEqual(229f, ph);

        Assert.IsTrue(InterludeWindowLayout.TryWindowSize("SummonedWnd", out float sw, out float sh),
            "SummonedWnd is missing from WindowLayouts.json");
        Assert.AreEqual(256f, sw);
        Assert.AreEqual(201f, sh);
    }

    [TestCase("PetWnd", "PetWnd_Status")]
    [TestCase("PetWnd", "PetWnd_Action")]
    [TestCase("PetWnd", "PetWnd_Inventory")]
    [TestCase("PetWnd", "PetActionWnd")]
    [TestCase("PetWnd", "PetInvenWnd")]
    [TestCase("PetWnd", "btnName")]
    [TestCase("PetWnd", "texFatigue")]
    [TestCase("PetWnd", "texWeight")]
    [TestCase("PetWnd", "TabCtrl_PetWnd_Inventory")]
    [TestCase("SummonedWnd", "SummonedWnd_Status")]
    [TestCase("SummonedWnd", "SummonedActionWnd")]
    [TestCase("SummonedWnd", "TabCtrl_SummonedWnd_Action")]
    public void Control_window_controls_are_in_the_extracted_layout(string window, string control)
    {
        Assert.IsTrue(InterludeWindowLayout.TryControlRect(window, control, out _, out _, out _, out _),
            window + "." + control + " is not in the extracted layout");
    }

    [Test]
    public void Layout_builds_both_plates_with_original_textures()
    {
        foreach (string layout in new[] { "PetWnd", "SummonedWnd" })
        {
            var host = new VisualElement();
            Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(host, layout), layout + " failed to lay out");
            Assert.IsNotNull(host.Q<VisualElement>("txtLvName"), layout + ".txtLvName missing");
            Assert.IsNotNull(host.Q<VisualElement>("texHP"), layout + ".texHP missing");
        }
    }

    [Test]
    public void Talk_is_the_second_plain_click_on_the_own_summon()
    {
        Assert.IsTrue(PetWindowPacketServices.IsTalkToOwnSummon(true, true, false));
        Assert.IsFalse(PetWindowPacketServices.IsTalkToOwnSummon(true, false, false), "first click only targets");
        Assert.IsFalse(PetWindowPacketServices.IsTalkToOwnSummon(false, true, false), "someone else\u0027s summon");
        Assert.IsFalse(PetWindowPacketServices.IsTalkToOwnSummon(true, true, true), "Ctrl is force-attack");
    }

    [Test]
    public void Exp_percent_uses_the_current_level_bounds()
    {
        var m = new SummonInfoNetMsg { Exp = 150, ExpLevelStart = 100, ExpLevelEnd = 200 };
        Assert.AreEqual(50f, PetWindow.ExpPercent(m), 0.001f);
        Assert.AreEqual(0f, PetWindow.ExpPercent(new SummonInfoNetMsg()), 0.001f);
        Assert.AreEqual(25f, PetWindow.Percent(1, 4), 0.001f);
    }
}
