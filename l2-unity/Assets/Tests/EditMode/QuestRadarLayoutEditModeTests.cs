using NUnit.Framework;

/// <summary>
/// Radar layout parity with Interlude <c>RadarContainerWnd</c> (102x102, <c>docs/ui-original/RadarMapWnd.json</c>)
/// and <c>engine.dll UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}</c>:
/// draw order Back -> Arrow -> North -> Self -> Target, single shared centre invariant, visible artwork
/// centering for <c>radar_myself</c>, and 5 px Interlude dot size.
/// </summary>
public sealed class QuestRadarLayoutEditModeTests
{
    const float Epsilon = 0.001f;

    [Test]
    public void BackAndArrowQuadsAre100CentredAt1()
    {
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, out float backLeft, out float backTop, out float backSize);
        Assert.AreEqual(100f, backSize, Epsilon);
        Assert.AreEqual(1f, backLeft, Epsilon);
        Assert.AreEqual(1f, backTop, Epsilon);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, out float arrowLeft, out float arrowTop, out float arrowSize);
        Assert.AreEqual(100f, arrowSize, Epsilon);
        Assert.AreEqual(1f, arrowLeft, Epsilon);
        Assert.AreEqual(1f, arrowTop, Epsilon);
    }

    [Test]
    public void DefaultContainerRectUsesThe102Window()
    {
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, out float left, out float top, out float size);
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, QuestRadarLayout.ContainerPx, out float explicitLeft,
            out float explicitTop, out float explicitSize);
        Assert.AreEqual(102f, QuestRadarLayout.ContainerPx, Epsilon);
        Assert.AreEqual(left, explicitLeft, Epsilon);
        Assert.AreEqual(top, explicitTop, Epsilon);
        Assert.AreEqual(size, explicitSize, Epsilon);
    }

    [Test]
    public void DrawOrderMatchesInterludeBackArrowNorthSelfTarget()
    {
        Assert.AreEqual(5, QuestRadarLayout.DrawOrder.Length);
        Assert.AreEqual(QuestRadarLayout.Part.Back, QuestRadarLayout.DrawOrder[0]);
        Assert.AreEqual(QuestRadarLayout.Part.Arrow, QuestRadarLayout.DrawOrder[1]);
        Assert.AreEqual(QuestRadarLayout.Part.North, QuestRadarLayout.DrawOrder[2]);
        Assert.AreEqual(QuestRadarLayout.Part.Self, QuestRadarLayout.DrawOrder[3]);
        Assert.AreEqual(QuestRadarLayout.Part.Target, QuestRadarLayout.DrawOrder[4]);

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
    public void SingleSharedCenterInvariantForDiscArrowSelfAndZeroBlip()
    {
        float container = QuestRadarLayout.ContainerPx;
        float expectedCenter = QuestRadarLayout.CenterPx(container);
        Assert.AreEqual(51f, expectedCenter, Epsilon);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, container, out float backL, out float backT, out float backS);
        Assert.AreEqual(expectedCenter, backL + backS * 0.5f, Epsilon, "radar_back centre X");
        Assert.AreEqual(expectedCenter, backT + backS * 0.5f, Epsilon, "radar_back centre Y");

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, container, out float arrowL, out float arrowT, out float arrowS);
        Assert.AreEqual(expectedCenter, arrowL + arrowS * 0.5f, Epsilon, "radar_arrow centre X");
        Assert.AreEqual(expectedCenter, arrowT + arrowS * 0.5f, Epsilon, "radar_arrow centre Y");

        QuestRadarLayout.SelfRect(container, out float selfL, out float selfT, out float selfS);
        float visibleSelfCenterX = selfL + selfS * 0.5f + QuestRadarLayout.SelfArtworkOffsetXPx;
        float visibleSelfCenterY = selfT + selfS * 0.5f + QuestRadarLayout.SelfArtworkOffsetYPx;
        Assert.AreEqual(expectedCenter, visibleSelfCenterX, Epsilon, "radar_myself visible silhouette centre X");
        Assert.AreEqual(expectedCenter, visibleSelfCenterY, Epsilon, "radar_myself visible silhouette centre Y");

        QuestRadarOrientation.RimBlipRect(container, 0f, 0f, QuestRadarLayout.TargetPx, out float blipL, out float blipT);
        Assert.AreEqual(expectedCenter, blipL + QuestRadarLayout.TargetPx * 0.5f, Epsilon, "zero-distance blip centre X");
        Assert.AreEqual(expectedCenter, blipT + QuestRadarLayout.TargetPx * 0.5f, Epsilon, "zero-distance blip centre Y");
    }

    [Test]
    public void ResolveContainerSizePxIgnoresPercentLengthAndFallsBackTo102()
    {
        Assert.AreEqual(102f, QuestRadarLayout.ResolveContainerSizePx(float.NaN, 100f, styleWidthIsPixels: false), Epsilon);
        Assert.AreEqual(102f, QuestRadarLayout.ResolveContainerSizePx(0f, 100f, styleWidthIsPixels: false), Epsilon);
        Assert.AreEqual(102f, QuestRadarLayout.ResolveContainerSizePx(102f, 100f, styleWidthIsPixels: false), Epsilon);
        Assert.AreEqual(120f, QuestRadarLayout.ResolveContainerSizePx(float.NaN, 120f, styleWidthIsPixels: true), Epsilon);
    }

    [Test]
    public void NorthMarkIsSmallerThanTextureAndRetailRedTint()
    {
        Assert.Less(QuestRadarLayout.NorthPx, QuestRadarLayout.NorthTexturePx);
        Assert.AreEqual(12f, QuestRadarLayout.NorthPx, Epsilon);
        Assert.Greater(QuestRadarLayout.NorthTintColor.r, 0.9f);
        Assert.Less(QuestRadarLayout.NorthTintColor.g, 0.1f);
        Assert.Less(QuestRadarLayout.NorthTintColor.b, 0.1f);
    }

    [Test]
    public void TargetBlipMatchesInterludeFivePixelProportionAndFitsCircularRing()
    {
        Assert.AreEqual(5f, QuestRadarLayout.TargetPx, Epsilon);
        Assert.Less(QuestRadarLayout.TargetPx, QuestRadarLayout.TargetTexturePx);
        Assert.AreEqual(36f, QuestRadarLayout.RimRadiusPx, Epsilon);
        Assert.LessOrEqual(QuestRadarLayout.RimRadiusPx + QuestRadarLayout.TargetPx * 0.5f, 38.6f,
            "clamped blip must remain on the circular metal ring of radar_back, never outside in empty space");
    }

    [Test]
    public void EveryDrawnPartHasTheOriginalResource()
    {
        Assert.AreEqual("Data/UI/Map/Radar/radar_back", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Back));
        Assert.AreEqual("Data/UI/Map/Radar/radar_arrow", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Arrow));
        Assert.AreEqual("Data/UI/Map/Radar/radar_n", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.North));
        Assert.AreEqual("Data/UI/Map/Radar/radar_myself", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Self));
        Assert.AreEqual("Data/UI/Map/Radar/radar_target", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.Target));

        string[] paths = QuestRadarLayout.ResourcePaths();
        Assert.AreEqual(QuestRadarLayout.DrawOrder.Length, paths.Length);
        for (int i = 0; i < paths.Length; i++)
            Assert.IsFalse(string.IsNullOrEmpty(paths[i]), "empty path at index " + i);
    }
}
