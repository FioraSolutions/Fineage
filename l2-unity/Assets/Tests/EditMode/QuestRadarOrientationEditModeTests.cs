using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class QuestRadarOrientationEditModeTests
{
    const float Epsilon = 0.001f;

    [Test]
    public void DialRotationOppositeCameraForward()
    {
        float north = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);
        Assert.AreEqual(0f, north, Epsilon);
        Assert.AreEqual(0f, QuestRadarOrientation.DialRotationDegrees(north), Epsilon);

        float east = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        // Facing +Z (L2 +X): north mark swings to the left rim => negative Z rotation.
        Assert.AreEqual(-90f, QuestRadarOrientation.DialRotationDegrees(east), Epsilon);

        float south = QuestRadarOrientation.CameraForwardAngleRad(Vector3.right);
        Assert.AreEqual(-180f, QuestRadarOrientation.DialRotationDegrees(south), Epsilon);

        float northEast = QuestRadarOrientation.CameraForwardAngleRad((Vector3.left + Vector3.forward).normalized);
        Assert.AreEqual(-45f, QuestRadarOrientation.DialRotationDegrees(northEast), 0.01f);
    }

    [Test]
    public void TargetArrowPointsRelativeToCameraMatchingBlipScreenSide()
    {
        float faceNorth = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);
        float northTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 0f, -1000f);
        Assert.AreEqual(0f, QuestRadarOrientation.TargetArrowRotationDegrees(northTarget, faceNorth), Epsilon);

        // Target East when facing North: blip is on the right (+X), so clockwise (+90 deg) points right.
        float eastTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1000f, 0f);
        Assert.AreEqual(90f, QuestRadarOrientation.TargetArrowRotationDegrees(eastTarget, faceNorth), Epsilon);

        // Target West when facing North: blip is on the left (-X), so counter-clockwise (-90 deg) points left.
        float westTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, -1000f, 0f);
        Assert.AreEqual(-90f, QuestRadarOrientation.TargetArrowRotationDegrees(westTarget, faceNorth), Epsilon);

        // Target North-East (45 deg) when facing North => +45 deg clockwise.
        float neTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1000f, -1000f);
        Assert.AreEqual(45f, QuestRadarOrientation.TargetArrowRotationDegrees(neTarget, faceNorth), 0.01f);

        // Facing East with target North: target is to the left => -90 deg.
        float faceEast = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        Assert.AreEqual(-90f, QuestRadarOrientation.TargetArrowRotationDegrees(northTarget, faceEast), Epsilon);
    }

    [Test]
    public void TryComputeArrowRotationHandlesZeroDistanceTeleportAndClear()
    {
        float faceNorth = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);

        // Target at player's exact position (zero distance): must return false without NaN.
        bool atSameSpot = QuestRadarOrientation.TryComputeArrowRotationDegrees(
            1000f, 2000f, 1000f, 2000f, faceNorth, out float zeroDeg);
        Assert.IsFalse(atSameSpot);
        Assert.AreEqual(0f, zeroDeg, Epsilon);
        Assert.IsFalse(float.IsNaN(zeroDeg));

        // Sub-threshold distance also hides arrow cleanly.
        bool tooClose = QuestRadarOrientation.TryComputeArrowRotationDegrees(
            1000f, 2000f, 1000.4f, 2000.3f, faceNorth, out float closeDeg);
        Assert.IsFalse(tooClose);
        Assert.IsFalse(float.IsNaN(closeDeg));

        // Non-finite inputs never produce NaN.
        Assert.IsFalse(QuestRadarOrientation.TryComputeArrowRotationDegrees(
            float.NaN, 0f, 100f, 0f, faceNorth, out float nanDeg));
        Assert.IsFalse(float.IsNaN(nanDeg));

        // Player west of target (5000, 2000) -> arrow points East (+90 deg).
        Assert.IsTrue(QuestRadarOrientation.TryComputeArrowRotationDegrees(
            1000f, 2000f, 5000f, 2000f, faceNorth, out float beforeTeleport));
        Assert.AreEqual(90f, beforeTeleport, Epsilon);

        // Player teleports east of target (9000, 2000) -> arrow immediately flips West (-90 deg).
        Assert.IsTrue(QuestRadarOrientation.TryComputeArrowRotationDegrees(
            9000f, 2000f, 5000f, 2000f, faceNorth, out float afterTeleport));
        Assert.AreEqual(-90f, afterTeleport, Epsilon);
    }

    [Test]
    public void NorthMarkSitsOutsideNeedleTipAlongNeedleVectorAtCardinalAnd45DegAngles()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = QuestRadarLayout.CenterPx(container);
        float[] anglesDeg = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
        float[] scales = { QuestRadarOrientation.MinDiscVerticalScale, QuestRadarOrientation.DiscVerticalScale, 0.85f };

        foreach (float scale in scales)
        {
            foreach (float deg in anglesDeg)
            {
                float bearing = deg * Mathf.Deg2Rad;
                QuestRadarOrientation.NorthNeedleTipOffset(bearing, scale, out float tipX, out float tipY);
                QuestRadarOrientation.NorthMarkRect(container, bearing, scale, out float left, out float top, out float sizePx);

                float visNx = left + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetXPx - center;
                float visNy = top + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetYPx - center;

                float tipLen = Mathf.Sqrt(tipX * tipX + tipY * tipY);
                float nLen = Mathf.Sqrt(visNx * visNx + visNy * visNy);
                Assert.Greater(nLen, tipLen, $"angle={deg}, scale={scale}: N is outward of the needle tip");

                float cross = tipX * visNy - tipY * visNx;
                float dot = tipX * visNx + tipY * visNy;
                Assert.AreEqual(0f, cross / (tipLen * nLen), 0.001f, $"angle={deg}, scale={scale}: N aligned with needle");
                Assert.Greater(dot, 0f);
            }
        }
    }

    [Test]
    public void VisibleNorthRectDoesNotContainNeedleTipEvery15Degrees()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = QuestRadarLayout.CenterPx(container);
        float half = QuestRadarLayout.NorthVisibleHalfPx;
        float[] scales = {
            QuestRadarOrientation.MinDiscVerticalScale,
            QuestRadarOrientation.DiscVerticalScale,
            QuestRadarOrientation.MaxDiscVerticalScale
        };

        for (int deg = 0; deg < 360; deg += 15)
        {
            foreach (float scale in scales)
            {
                float bearing = deg * Mathf.Deg2Rad;
                QuestRadarOrientation.NorthNeedleTipOffset(bearing, scale, out float tipX, out float tipY);
                QuestRadarOrientation.NorthMarkRect(container, bearing, scale, out float left, out float top, out float sizePx);
                float visNx = left + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetXPx - center;
                float visNy = top + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetYPx - center;

                float rectLeft = visNx - half;
                float rectRight = visNx + half;
                float rectTop = visNy - half;
                float rectBottom = visNy + half;
                bool containsTip = tipX >= rectLeft && tipX <= rectRight && tipY >= rectTop && tipY <= rectBottom;
                Assert.IsFalse(containsTip, $"angle={deg}, vscale={scale}: visible N rect contains the needle tip");

                float dx = Mathf.Max(rectLeft - tipX, tipX - rectRight, 0f);
                float dy = Mathf.Max(rectTop - tipY, tipY - rectBottom, 0f);
                // Outside on at least one axis; the gap to the rectangle is positive.
                float gap = (tipX < rectLeft || tipX > rectRight || tipY < rectTop || tipY > rectBottom)
                    ? Mathf.Max(dx, dy)
                    : -1f;
                if (tipX >= rectLeft && tipX <= rectRight)
                    gap = Mathf.Min(Mathf.Abs(tipY - rectTop), Mathf.Abs(tipY - rectBottom));
                else if (tipY >= rectTop && tipY <= rectBottom)
                    gap = Mathf.Min(Mathf.Abs(tipX - rectLeft), Mathf.Abs(tipX - rectRight));
                else
                    gap = Mathf.Sqrt(dx * dx + dy * dy);
                Assert.Greater(gap, 0.05f, $"angle={deg}, vscale={scale}: needle tip must keep a positive margin outside visible N");
            }
        }
    }

    [Test]
    public void VisibleNorthRectStaysInsideContainerAtCardinalDiagonalAndAllDiscScales()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = QuestRadarLayout.CenterPx(container);
        float half = QuestRadarLayout.NorthVisibleHalfPx;
        float[] anglesDeg = { 0f, 45f, 90f, 180f, 270f };
        float[] scales = {
            QuestRadarOrientation.MinDiscVerticalScale,
            QuestRadarOrientation.DiscVerticalScale,
            QuestRadarOrientation.MaxDiscVerticalScale
        };

        foreach (float scale in scales)
        {
            foreach (float deg in anglesDeg)
            {
                float bearing = deg * Mathf.Deg2Rad;
                QuestRadarOrientation.NorthMarkRect(container, bearing, scale, out float left, out float top, out float sizePx);
                float visNx = left + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetXPx;
                float visNy = top + sizePx * 0.5f + QuestRadarLayout.NorthArtworkOffsetYPx;
                Assert.Greater(visNx - half, 0f, $"angle={deg}, vscale={scale}: visible N left");
                Assert.Greater(visNy - half, 0f, $"angle={deg}, vscale={scale}: visible N top");
                Assert.Less(visNx + half, container, $"angle={deg}, vscale={scale}: visible N right");
                Assert.Less(visNy + half, container, $"angle={deg}, vscale={scale}: visible N bottom");
            }
        }
    }

    [Test]
    public void RimBlipEastUsesHorizontalRadius()
    {
        float halfPi = Mathf.PI * 0.5f;
        QuestRadarOrientation.RimBlipRect(QuestRadarLayout.ContainerPx, halfPi, 1f, QuestRadarLayout.TargetPx,
            out float left, out float top);
        float center = QuestRadarLayout.CenterPx(QuestRadarLayout.ContainerPx);
        float half = QuestRadarLayout.TargetPx * 0.5f;
        Assert.AreEqual(center + QuestRadarLayout.RimRadiusPx - half, left, Epsilon);
        Assert.AreEqual(center - half, top, Epsilon);
    }

    [Test]
    public void BlipSizeIsConstantAndFarTargetsClampToScaledRim()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = QuestRadarLayout.CenterPx(container);
        float[] anglesDeg = { 0f, 45f, 90f, 180f, 270f };

        float frac = QuestRadarOrientation.QuestBlipRadiusFraction(20000f, 4000f);
        Assert.AreEqual(1f, frac, Epsilon);
        Assert.AreEqual(6.72f, QuestRadarLayout.TargetPx, Epsilon);

        foreach (float deg in anglesDeg)
        {
            float rad = deg * Mathf.Deg2Rad;
            QuestRadarOrientation.RimBlipRect(container, rad, frac, QuestRadarLayout.TargetPx,
                QuestRadarOrientation.DiscVerticalScale, out float left, out float top);
            float bx = left + QuestRadarLayout.TargetPx * 0.5f - center;
            float by = (top + QuestRadarLayout.TargetPx * 0.5f - center) / QuestRadarOrientation.DiscVerticalScale;
            float unSquashedRadius = Mathf.Sqrt(bx * bx + by * by);
            Assert.AreEqual(QuestRadarLayout.RimRadiusPx, unSquashedRadius, 0.01f,
                $"angle={deg}: clamped blip must sit on the scaled rim");
        }
    }

    [Test]
    public void CameraForwardMatchesTargetBearingConvention()
    {
        float fromCamera = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        float fromTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1f, 0f);
        Assert.AreEqual(fromCamera, fromTarget, Epsilon);
    }

    [Test]
    public void ArrowAndBackUseSeparateRotationsNotSum()
    {
        float face = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        float toAng = QuestRadarOrientation.TargetBearingRad(0f, 0f, 0f, -1000f);
        float rel = toAng - face;

        float backOnly = QuestRadarOrientation.DialRotationDegrees(face);
        float arrowOnly = QuestRadarOrientation.TargetArrowRotationDegrees(toAng, face);
        float wrongDoubleOnArrow = backOnly + arrowOnly;

        Assert.AreEqual(rel * Mathf.Rad2Deg, arrowOnly, Epsilon);
        Assert.AreNotEqual(wrongDoubleOnArrow, arrowOnly,
            "arrow must not inherit dial rotation from a shared parent");
    }

    [Test]
    public void CameraPitchDegreesExtractsDownwardElevation()
    {
        Assert.AreEqual(0f, QuestRadarOrientation.CameraPitchDegrees(Vector3.forward), Epsilon);

        Vector3 defaultFwd = Quaternion.Euler(QuestRadarOrientation.DefaultCameraPitchDegrees, 0f, 0f) * Vector3.forward;
        Assert.AreEqual(QuestRadarOrientation.DefaultCameraPitchDegrees,
            QuestRadarOrientation.CameraPitchDegrees(defaultFwd), 0.01f);

        Vector3 steepFwd = Quaternion.Euler(45f, 120f, 0f) * Vector3.forward;
        Assert.AreEqual(45f, QuestRadarOrientation.CameraPitchDegrees(steepFwd), 0.01f);

        Assert.AreEqual(QuestRadarOrientation.DefaultCameraPitchDegrees,
            QuestRadarOrientation.CameraPitchDegrees(Vector3.zero), Epsilon);
    }

    [Test]
    public void DiscVerticalScaleMatchesDefaultPitchAndRespondsToCameraTilt()
    {
        float atDefault = QuestRadarOrientation.DiscVerticalScaleForPitch(
            QuestRadarOrientation.DefaultCameraPitchDegrees);
        Assert.AreEqual(QuestRadarOrientation.DiscVerticalScale, atDefault, 0.001f);

        float atFlat = QuestRadarOrientation.DiscVerticalScaleForPitch(0f);
        float atUp = QuestRadarOrientation.DiscVerticalScaleForPitch(-30f);
        float atSteep = QuestRadarOrientation.DiscVerticalScaleForPitch(45f);
        float atTopDown = QuestRadarOrientation.DiscVerticalScaleForPitch(80f);

        Assert.AreEqual(QuestRadarOrientation.MinDiscVerticalScale, atFlat, Epsilon);
        Assert.AreEqual(QuestRadarOrientation.MinDiscVerticalScale, atUp, Epsilon);
        Assert.Greater(atSteep, atDefault);
        Assert.Less(atSteep, QuestRadarOrientation.MaxDiscVerticalScale);
        Assert.AreEqual(QuestRadarOrientation.MaxDiscVerticalScale, atTopDown, Epsilon);
    }

    [Test]
    public void RimBlipVerticalScaleTracksDynamicDiscTilt()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = QuestRadarLayout.CenterPx(container);
        float steepScale = 0.85f;

        // North blip shifts upward as the ellipse opens vertically.
        QuestRadarOrientation.RimBlipRect(container, 0f, 1f, QuestRadarLayout.TargetPx, steepScale,
            out float northLeft, out float northTop);
        Assert.AreEqual(center - QuestRadarLayout.TargetPx * 0.5f, northLeft, Epsilon);
        Assert.AreEqual(center - QuestRadarLayout.RimRadiusPx * steepScale - QuestRadarLayout.TargetPx * 0.5f,
            northTop, Epsilon);

        // East blip horizontal position is unaffected by vertical scale.
        QuestRadarOrientation.RimBlipRect(container, Mathf.PI * 0.5f, 1f, QuestRadarLayout.TargetPx, steepScale,
            out float eastLeft, out float eastTop);
        Assert.AreEqual(center + QuestRadarLayout.RimRadiusPx - QuestRadarLayout.TargetPx * 0.5f, eastLeft, Epsilon);
        Assert.AreEqual(center - QuestRadarLayout.TargetPx * 0.5f, eastTop, Epsilon);
    }

    [Test]
    public void QuestBlipRadiusFractionProjectsAndClampsToRim()
    {
        Assert.AreEqual(0f, QuestRadarOrientation.QuestBlipRadiusFraction(0f, 4000f), Epsilon);
        Assert.AreEqual(0.25f, QuestRadarOrientation.QuestBlipRadiusFraction(1000f, 4000f), Epsilon);
        Assert.AreEqual(1f, QuestRadarOrientation.QuestBlipRadiusFraction(4000f, 4000f), Epsilon);
        Assert.AreEqual(1f, QuestRadarOrientation.QuestBlipRadiusFraction(12000f, 4000f), Epsilon);
        Assert.AreEqual(1f, QuestRadarOrientation.QuestBlipRadiusFraction(500f, 0f), Epsilon);
    }

    [Test]
    public void RequiredInterludeRadarTexturesLoadAndHudCleansUpRadarWnd()
    {
        string[] paths = QuestRadarLayout.ResourcePaths();
        Assert.AreEqual(5, paths.Length);
        foreach (string path in paths)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            Assert.IsNotNull(tex, "Required Interlude radar texture missing: " + path);
        }

        string hudPath = Path.Combine(Application.dataPath, "Scripts/UI/Game/Quest/QuestRadarHud.cs");
        Assert.IsTrue(File.Exists(hudPath), "Missing QuestRadarHud.cs");
        string hud = File.ReadAllText(hudPath);
        StringAssert.Contains("DiscVerticalScaleForPitch", hud);
        StringAssert.Contains("Debug.LogError", hud);
        StringAssert.Contains("_icons.RemoveFromHierarchy()", hud);
    }
}
