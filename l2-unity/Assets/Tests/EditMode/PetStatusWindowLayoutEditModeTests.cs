using NUnit.Framework;

/// <summary>
/// Interlude <c>PetStatusWnd</c> (interface.xdat + PetStatusWnd.uc): the summon stat window must resolve from the
/// imported layout asset at the retail 176×46 with its gauges on the 12 px SmallWnd gutter, and carry the art the
/// original draws. A missing window here means the client cannot show a summon's stats at all.
/// </summary>
public sealed class PetStatusWindowLayoutEditModeTests
{
    [Test]
    public void PetStatusWnd_resolves_the_retail_rect()
    {
        bool ok = InterludeWindowLayout.TryWindowSize("PetStatusWnd", out float width, out float height);
        Assert.IsTrue(ok, "PetStatusWnd is missing from WindowLayouts.json (regenerate with tools/ui-extract/compile_window_layout.py)");
        Assert.AreEqual(176f, width);
        Assert.AreEqual(46f, height);
    }

    [Test]
    public void PetStatusWnd_gauges_and_name_sit_on_the_plate()
    {
        AssertControl("PetName", 16f, 6f, 150f, 14f);
        AssertControl("barHP", 16f, 19f, 150f, 6f);
        AssertControl("barMP", 16f, 26f, 150f, 6f);
        AssertControl("barFATIGUE", 16f, 33f, 150f, 6f);
        AssertControl("btnBuff", 1f, 6f, 11f, 13f);
    }

    static void AssertControl(string name, float left, float top, float width, float height)
    {
        bool ok = InterludeWindowLayout.TryControlRect("PetStatusWnd", name, out float x, out float y, out float w, out float h);
        Assert.IsTrue(ok, "PetStatusWnd." + name + " is not in the extracted layout");
        Assert.AreEqual(left, x, 0.01f, name + " left");
        Assert.AreEqual(top, y, 0.01f, name + " top");
        Assert.AreEqual(width, w, 0.01f, name + " width");
        Assert.AreEqual(height, h, 0.01f, name + " height");
    }
}
