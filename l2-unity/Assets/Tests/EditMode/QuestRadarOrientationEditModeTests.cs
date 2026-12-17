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
}