using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Quest arrow orientation regression: <c>etc_questguide00/01/02</c> point along their local +X (measured width
/// profile: widest barbs at −X ≈ 0.81, thin tip at +X ≈ 0.02), while <c>Quaternion.LookRotation</c> aims local +Z.
/// Aiming the overhead arrow with a bare look-at put it ~90° to the right of the target. The fix is the shared
/// <see cref="VectorUtils.UeXForwardYaw"/> (UE2 X-forward → Unity Z-forward, −90° yaw). These tests pin the axis
/// by transforming the mesh's own forward axis (<c>rot * Vector3.right</c>), not by comparing Euler numbers —
/// a wrong local axis is exactly what an Euler assertion would hide.
/// </summary>
public sealed class UeXForwardYawEditModeTests
{
    const float Tolerance = 1e-3f;

    [Test]
    public void UnityForward_PutsLocalPlusXOnTheTarget()
    {
        // Target straight ahead in Unity terms: local +X must end up on +Z.
        Quaternion rot = VectorUtils.UeXForwardYaw(Vector3.forward);
        Assert.That(Vector3.Distance(rot * Vector3.right, Vector3.forward), Is.LessThan(Tolerance));
    }

    [Test]
    public void UnityForward_LocalPlusZDoesNotPointAtTheTarget()
    {
        // The regression: LookRotation without the −90 yaw leaves local +Z on the target.
        Quaternion rot = VectorUtils.UeXForwardYaw(Vector3.forward);
        Assert.That(Vector3.Distance(rot * Vector3.forward, Vector3.forward), Is.GreaterThan(0.5f));
    }

    [Test]
    public void UnityRight_PutsLocalPlusXOnTheTarget()
    {
        Quaternion rot = VectorUtils.UeXForwardYaw(Vector3.right);
        Assert.That(Vector3.Distance(rot * Vector3.right, Vector3.right), Is.LessThan(Tolerance));
    }

    [Test]
    public void Diagonal_PutsLocalPlusXAlongFlattenedDirection()
    {
        Vector3 direction = new Vector3(1f, 7f, 1f);
        Vector3 expected = new Vector3(direction.x, 0f, direction.z).normalized;
        Quaternion rot = VectorUtils.UeXForwardYaw(direction);
        Assert.That(Vector3.Distance(rot * Vector3.right, expected), Is.LessThan(Tolerance));
    }

    [Test]
    public void VerticalOnly_IsIdentity()
    {
        Assert.That(VectorUtils.UeXForwardYaw(new Vector3(0f, 12f, 0f)), Is.EqualTo(Quaternion.identity));
        Assert.That(VectorUtils.UeXForwardYaw(Vector3.zero), Is.EqualTo(Quaternion.identity));
    }

    [Test]
    public void PitchAndRollAreZeroed()
    {
        // DrawQuestArrow keeps the yaw only; a 3D look-at must not tilt the arrow.
        Quaternion rot = VectorUtils.UeXForwardYaw(new Vector3(1f, 50f, 2f));
        Assert.That(Vector3.Distance((rot * Vector3.up).normalized, Vector3.up), Is.LessThan(Tolerance));
    }
}
