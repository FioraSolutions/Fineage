using NUnit.Framework;

/// <summary>
/// Radar backdrop regression: the compass drew the rotating arrow, north, self and the quest blip
/// but never <c>radar_back</c>, so the marks floated on the world instead of on the metal disc.
/// The original <c>RadarContainerWnd</c> is 102x102 with both disc parts as 100x100 quads centred at
/// (1,1), and the draw order is back, arrow, north, self, target (engine.dll
/// <c>UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}</c>). Pinning the rects and the order
/// here keeps a part list without the backdrop — or with it added on top — from coming back.
/// </summary>
public sealed class QuestRadarLayoutEditModeTests
{
    [Test]
    public void BackAndArrowQuadsAre100CentredAt1()
    {
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, out float backLeft, out float backTop, out float backSize);
        Assert.AreEqual(100f, backSize);
        Assert.AreEqual(1f, backLeft);
        Assert.AreEqual(1f, backTop);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, out float arrowLeft, out float arrowTop, out float arrowSize);
        Assert.AreEqual(100f, arrowSize);
        Assert.AreEqual(1f, arrowLeft);
        Assert.AreEqual(1f, arrowTop);
    }

    [Test]
    public void DefaultContainerRectUsesThe102Window()
    {
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, out float left, out float top, out float size);
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, QuestRadarLayout.ContainerPx, out float explicitLeft,
            out float explicitTop, out float explicitSize);
        Assert.AreEqual(102f, QuestRadarLayout.ContainerPx);
        Assert.AreEqual(left, explicitLeft);
        Assert.AreEqual(top, explicitTop);
        Assert.AreEqual(size, explicitSize);
    }

    [Test]
    public void BackIsDrawnBeforeNorthAndSelf()
    {
        Assert.AreEqual(QuestRadarLayout.Part.Back, QuestRadarLayout.DrawOrder[0]);
        Assert.Less(
            System.Array.IndexOf(QuestRadarLayout.DrawOrder, QuestRadarLayout.Part.Back),
            System.Array.IndexOf(QuestRadarLayout.DrawOrder, QuestRadarLayout.Part.North));
        Assert.Less(
            System.Array.IndexOf(QuestRadarLayout.DrawOrder, QuestRadarLayout.Part.North),
            System.Array.IndexOf(QuestRadarLayout.DrawOrder, QuestRadarLayout.Part.Self));
    }

    [Test]
    public void DrawOrderCoversEveryHudPartOnceAndSkipsCentreArrow()
    {
        Assert.AreEqual(4, QuestRadarLayout.DrawOrder.Length);
        Assert.IsFalse(System.Array.Exists(QuestRadarLayout.DrawOrder, p => p == QuestRadarLayout.Part.Arrow));
        foreach (QuestRadarLayout.Part drawn in QuestRadarLayout.DrawOrder)
        {
            int count = 0;
            foreach (QuestRadarLayout.Part again in QuestRadarLayout.DrawOrder)
            {
                if (again == drawn)
                    count++;
            }

            Assert.AreEqual(1, count, "part " + drawn);
        }
    }

    [Test]
    public void NorthMarkIsSmallerThanTextureAndRetailRedTint()
    {
        Assert.Less(QuestRadarLayout.NorthPx, QuestRadarLayout.NorthTexturePx);
        Assert.AreEqual(12f, QuestRadarLayout.NorthPx);
        Assert.Greater(QuestRadarLayout.NorthTintColor.r, 0.9f);
        Assert.Less(QuestRadarLayout.NorthTintColor.g, 0.1f);
        Assert.Less(QuestRadarLayout.NorthTintColor.b, 0.1f);
    }

    [Test]
    public void EveryDrawnPartHasTheOriginalResource()
    {
        Assert.AreEqual("Data/UI/Map/Radar/radar_back", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Back));
        Assert.AreEqual("Data/UI/Map/Radar/radar_n", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.North));
        Assert.AreEqual("Data/UI/Map/Radar/radar_myself", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Self));
        Assert.AreEqual("Data/UI/Map/Radar/radar_target", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Target));

        string[] paths = QuestRadarLayout.ResourcePaths();
        Assert.AreEqual(QuestRadarLayout.DrawOrder.Length, paths.Length);
        Assert.Contains("Data/UI/Map/Radar/radar_back", paths);
    }

    [Test]
    public void RimRadiusUsesTheNorthMarkQuadSize()
    {
        Assert.AreEqual(42f, QuestRadarLayout.DiscQuadPx * 0.5f - QuestRadarLayout.NorthPx * 0.5f - 2f);
        Assert.AreEqual(42f, QuestRadarLayout.RimRadiusPx);
    }

    [Test]
    public void NorthMarkUsesRimPlacementNotContainerCentre()
    {
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.North, out _, out float centredTop, out _);
        QuestRadarOrientation.NorthMarkRect(QuestRadarLayout.ContainerPx, out _, out float rimTop, out _);
        Assert.AreEqual(45f, centredTop);
        Assert.Less(rimTop, centredTop);
    }

    [Test]
    public void UndrawnOriginalPartsAreDeclared()
    {
        // AGENTS.md rule 2/4: a part the client does not draw is a declared gap, not a silent omission.
        string[] names = new string[QuestRadarLayout.UndrawnParts.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = QuestRadarLayout.UndrawnParts[i].QuadName;

        Assert.Contains("radar_arrow", names);
        Assert.Contains("radar_time", names);
        Assert.Contains("radar_dot_enemy", names);
        Assert.Contains("radar_dot_party", names);
        Assert.Contains("radar_dot_tutorial1", names);
        Assert.Contains("radar_dot_tutorial2", names);
        Assert.Contains("ln", names);

        // A declared gap must not also be a drawn part.
        foreach (string name in names)
            Assert.IsFalse(
                System.Array.IndexOf(QuestRadarLayout.ResourcePaths(), "Data/UI/Map/Radar/" + name) >= 0,
                "undrawn part " + name + " is in the draw list");
    }
}
