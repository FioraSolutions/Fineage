using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class QuestRadarOrientationEditModeTests
{
    const float Epsilon = 0.0001f;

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
    }

    [Test]
    public void TargetArrowPointsRelativeToCamera()
    {
        float face = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);
        float target = QuestRadarOrientation.TargetBearingRad(0f, 0f, 0f, -1000f);
        Assert.AreEqual(0f, QuestRadarOrientation.TargetArrowRotationDegrees(target, face), Epsilon);

        float eastTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1000f, 0f);
        Assert.AreEqual(-90f, QuestRadarOrientation.TargetArrowRotationDegrees(eastTarget, face), Epsilon);
    }

    [Test]
    public void NorthMarkSitsOnEllipticalRim()
    {
        QuestRadarOrientation.NorthMarkRect(QuestRadarLayout.ContainerPx, out float left, out float top,
            out float sizePx);
        Assert.AreEqual(12f, sizePx);
        Assert.AreEqual(45f, left);
        float center = QuestRadarLayout.ContainerPx * 0.5f;
        float expectedTop = center
                            - QuestRadarLayout.RimRadiusPx * QuestRadarOrientation.DiscVerticalScale
                            - sizePx * 0.5f;
        Assert.AreEqual(expectedTop, top, Epsilon);
    }

    [Test]
    public void RimBlipEastUsesHorizontalRadius()
    {
        float halfPi = Mathf.PI * 0.5f;
        QuestRadarOrientation.RimBlipRect(QuestRadarLayout.ContainerPx, halfPi, 1f, 8f, out float left, out float top);
        float center = QuestRadarLayout.ContainerPx * 0.5f;
        Assert.AreEqual(center + QuestRadarLayout.RimRadiusPx - 4f, left, Epsilon);
        Assert.AreEqual(center - 4f, top, Epsilon);
    }

    [Test]
    public void CameraForwardMatchesTargetBearingConvention()
    {
        float fromCamera = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        float fromTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1f, 0f);
        Assert.AreEqual(fromCamera, fromTarget, Epsilon);
    }

    [Test]
    public void NorthRimOrbitsEllipseWhenCameraYaws()
    {
        float container = QuestRadarLayout.ContainerPx;
        float center = container * 0.5f;

        QuestRadarOrientation.RimBlipRect(container, QuestRadarOrientation.NorthRimBearingRad(0f), 1f,
            QuestRadarLayout.NorthPx, out _, out float topNorth);
        Assert.AreEqual(
            center - QuestRadarLayout.RimRadiusPx * QuestRadarOrientation.DiscVerticalScale - 6f,
            topNorth,
            Epsilon);

        float faceEast = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        QuestRadarOrientation.RimBlipRect(container, QuestRadarOrientation.NorthRimBearingRad(faceEast), 1f,
            QuestRadarLayout.NorthPx, out float leftEast, out float topEast);
        Assert.Less(leftEast, center - 6f);
        Assert.AreEqual(center - 6f, topEast, Epsilon);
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

        Assert.AreEqual(-rel * Mathf.Rad2Deg, arrowOnly, Epsilon);
        Assert.AreNotEqual(wrongDoubleOnArrow, arrowOnly,
            "arrow must not inherit dial rotation from a shared parent");
        Assert.AreNotEqual(backOnly, arrowOnly,
            "facing east with target north: back and arrow need different Z angles");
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
        float center = container * 0.5f;
        float steepScale = 0.85f;

        // North blip shifts upward as the ellipse opens vertically.
        QuestRadarOrientation.RimBlipRect(container, 0f, 1f, QuestRadarLayout.NorthPx, steepScale,
            out float northLeft, out float northTop);
        Assert.AreEqual(center - QuestRadarLayout.NorthPx * 0.5f, northLeft, Epsilon);
        Assert.AreEqual(center - QuestRadarLayout.RimRadiusPx * steepScale - QuestRadarLayout.NorthPx * 0.5f,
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
        Assert.AreEqual(4, paths.Length);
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
