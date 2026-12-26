using NUnit.Framework;

/// <summary>
/// Radar layout parity with Interlude <c>RadarContainerWnd</c> (102x102, <c>docs/ui-original/RadarMapWnd.json</c>)
/// and <c>engine.dll UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}</c>:
/// draw order Back -> Arrow -> North -> Self -> Target, single shared centre invariant, visible artwork
/// centering for <c>radar_myself</c>, and 6.72 px blips (<c>TargetTexturePx * DiscScale</c>).
/// </summary>
public sealed class QuestRadarLayoutEditModeTests
{
    const float Epsilon = 0.001f;

    [Test]
    public void BackAndArrowQuadsShareDiscScaleAndStayCentred()
    {
        Assert.AreEqual(100f, QuestRadarLayout.DiscQuadPx, Epsilon);
        Assert.AreEqual(0.84f, QuestRadarLayout.DiscScale, Epsilon);
        float drawn = QuestRadarLayout.DiscQuadPx * QuestRadarLayout.DiscScale;
        float expectedLeft = (QuestRadarLayout.ContainerPx - drawn) * 0.5f;

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, out float backLeft, out float backTop, out float backSize);
        Assert.AreEqual(drawn, backSize, Epsilon);
        Assert.AreEqual(expectedLeft, backLeft, Epsilon);
        Assert.AreEqual(expectedLeft, backTop, Epsilon);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, out float arrowLeft, out float arrowTop, out float arrowSize);
        Assert.AreEqual(drawn, arrowSize, Epsilon);
        Assert.AreEqual(expectedLeft, arrowLeft, Epsilon);
        Assert.AreEqual(expectedLeft, arrowTop, Epsilon);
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
        Assert.AreEqual(expectedCenter, visibleSelfCenterX, Epsilon, "radar_myself visible silhouette centre X");
        // #2933: vertically the silhouette is anchored by its feet, bottom edge on the shared centre.
        Assert.AreEqual(expectedCenter, selfT + selfS, Epsilon, "radar_myself bottom edge (feet) on centre Y");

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
    public void NorthMarkIsNativeTextureSizeAndRetailRedTint()
    {
        // #2933: the original radar_n quad is 16x16; the 12 px quad resampled and damaged the glyph.
        Assert.AreEqual(QuestRadarLayout.NorthTexturePx, QuestRadarLayout.NorthPx, Epsilon);
        Assert.AreEqual(16f, QuestRadarLayout.NorthPx, Epsilon);
        Assert.Greater(QuestRadarLayout.NorthTintColor.r, 0.9f);
        Assert.Less(QuestRadarLayout.NorthTintColor.g, 0.1f);
        Assert.Less(QuestRadarLayout.NorthTintColor.b, 0.1f);
    }

    [Test]
    public void TargetBlipUsesScaledOriginalTextureQuadAndScaledRim()
    {
        // docs/ui-original/shots/Radar-original-vs-fineage.png draws radar_target at its native 8x8
        // (visible red disc about 6 px), on the east needle at rim radius 40 in the 100 px geometry.
        Assert.AreEqual(6.72f, QuestRadarLayout.TargetPx, Epsilon);
        Assert.AreEqual(QuestRadarLayout.TargetTexturePx * QuestRadarLayout.DiscScale, QuestRadarLayout.TargetPx, Epsilon);
        Assert.AreEqual(40f, QuestRadarLayout.OriginalRimRadiusPx, Epsilon);
        Assert.AreEqual(40f * QuestRadarLayout.DiscScale, QuestRadarLayout.RimRadiusPx, Epsilon);
        Assert.LessOrEqual(QuestRadarLayout.RimRadiusPx, QuestRadarLayout.DiscHalfPx,
            "clamped blip centre stays inside the needle tips of the drawn disc");
    }

    [Test]
    public void UndrawnOriginalPartsAreDeclared()
    {
        // AGENTS.md rule 2/4: a part the client does not draw is a declared gap, not a silent omission.
        string[] names = new string[QuestRadarLayout.UndrawnParts.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = QuestRadarLayout.UndrawnParts[i].QuadName;

        Assert.Contains("radar_time", names);
        Assert.Contains("radar_dot_enemy", names);
        Assert.Contains("radar_dot_party", names);
        Assert.Contains("radar_dot_tutorial1", names);
        Assert.Contains("radar_dot_tutorial2", names);
        Assert.Contains("ln", names);
        Assert.IsFalse(System.Array.IndexOf(names, "radar_arrow") >= 0, "radar_arrow is drawn when a quest is tracked");

        foreach (string name in names)
            Assert.IsFalse(
                System.Array.IndexOf(QuestRadarLayout.ResourcePaths(), "Data/UI/Map/Radar/" + name) >= 0,
                "undrawn part " + name + " is in the draw list");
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

    [Test]
    public void SelfRectFeetBottomEdgeSitsOnRadarCenter()
    {
        // #2933: player icon centred by the feet, pivot (0.5, 0) of the 16x16 radar_myself image.
        foreach (float container in new[] { QuestRadarLayout.ContainerPx, 120f })
        {
            float center = QuestRadarLayout.CenterPx(container);
            QuestRadarLayout.SelfRect(container, out float left, out float top, out float size);
            Assert.AreEqual(16f, size, Epsilon);
            Assert.AreEqual(center, top + size, Epsilon, "bottom edge of radar_myself == radar centre");
            Assert.AreEqual(center - size, top, Epsilon, "whole silhouette quad lies above the radar centre");
            float visibleCenterX = left + size * 0.5f + QuestRadarLayout.SelfArtworkOffsetXPx;
            Assert.AreEqual(center, visibleCenterX, Epsilon, "horizontally centred visible silhouette");
        }
    }

    [Test]
    public void ScreenEdgeShiftMovesWholeRadarByNativeNorthOverflowOnly()
    {
        // Right: north pointing right, visible N right edge = 51 + 42 + 5.5 + 0.5 + 5.5 = 104.5 -> 2.5 px past 102.
        Assert.AreEqual(2.5f, QuestRadarLayout.ScreenEdgeShiftLeftPx, Epsilon);
        // Top: north pointing up at max tilt 0.94, visible N top = 51 - 39.48 - 6 - 5.5 = 0.02 -> no overflow.
        Assert.AreEqual(0f, QuestRadarLayout.ScreenEdgeShiftDownPx, Epsilon);
        Assert.AreEqual(0.84f, QuestRadarLayout.DiscScale, Epsilon, "disc keeps its size");
    }
}
