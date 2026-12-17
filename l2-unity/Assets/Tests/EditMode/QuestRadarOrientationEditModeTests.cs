using NUnit.Framework;
using UnityEngine;

public sealed class QuestRadarOrientationEditModeTests
{
    const float Epsilon = 0.0001f;

    [Test]
    public void DialRotationOppositeCameraForward()
    {
        float north = QuestRadarOrientation.CameraForwardAngleRad(Vector3.right);
        Assert.AreEqual(0f, north, Epsilon);
        Assert.AreEqual(0f, QuestRadarOrientation.DialRotationDegrees(north), Epsilon);

        float east = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        // Facing +Z (L2 +X): north mark swings to the left rim => negative Z rotation.
        Assert.AreEqual(-90f, QuestRadarOrientation.DialRotationDegrees(east), Epsilon);

        float south = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);
        Assert.AreEqual(-180f, QuestRadarOrientation.DialRotationDegrees(south), Epsilon);
    }

    [Test]
    public void TargetArrowPointsRelativeToCamera()
    {
        float face = QuestRadarOrientation.CameraForwardAngleRad(Vector3.right);
        float target = QuestRadarOrientation.TargetBearingRad(0f, 0f, 0f, 1000f);
        Assert.AreEqual(0f, QuestRadarOrientation.TargetArrowRotationDegrees(target, face), Epsilon);

        float eastTarget = QuestRadarOrientation.TargetBearingRad(0f, 0f, 1000f, 0f);
        Assert.AreEqual(-90f, QuestRadarOrientation.TargetArrowRotationDegrees(eastTarget, face), Epsilon);
    }

    [Test]
    public void NorthMarkSitsOnEllipticalRim()
    {
        QuestRadarOrientation.NorthMarkRect(QuestRadarLayout.ContainerPx, out float left, out float top,
            out float sizePx);
        Assert.AreEqual(16f, sizePx);
        Assert.AreEqual(43f, left);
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
            QuestRadarLayout.NorthPx, out _, out float topNorth, out _);
        Assert.AreEqual(
            center - QuestRadarLayout.RimRadiusPx * QuestRadarOrientation.DiscVerticalScale - 8f,
            topNorth,
            Epsilon);

        float faceEast = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        QuestRadarOrientation.RimBlipRect(container, QuestRadarOrientation.NorthRimBearingRad(faceEast), 1f,
            QuestRadarLayout.NorthPx, out float leftEast, out float topEast, out _);
        Assert.Less(leftEast, center - 8f);
        Assert.AreEqual(center - 8f, topEast, Epsilon);
    }

    [Test]
    public void ArrowAndBackUseSeparateRotationsNotSum()
    {
        float face = QuestRadarOrientation.CameraForwardAngleRad(Vector3.forward);
        float toAng = QuestRadarOrientation.TargetBearingRad(0f, 0f, 0f, 1000f);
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
}