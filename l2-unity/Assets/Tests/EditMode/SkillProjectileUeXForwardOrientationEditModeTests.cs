using NUnit.Framework;
using UnityEngine;

/// <summary>
/// NSkillProjectile static meshes (e.g. Ice Dagger <c>watericedagger00</c>) are UE2 X-forward.
/// Launch/in-flight rotation must use <see cref="VectorUtils.UeXForwardLookRotation"/>, not +90° yaw.
/// Refs #2860.
/// </summary>
public sealed class SkillProjectileUeXForwardOrientationEditModeTests
{
    const float Tolerance = 1e-3f;

    [Test]
    public void UeXForwardLookRotation_puts_local_plus_X_on_full_3D_direction()
    {
        Vector3 direction = new Vector3(3f, 4f, 5f);
        Quaternion rot = VectorUtils.UeXForwardLookRotation(direction);
        Vector3 expected = direction.normalized;
        Assert.That(Vector3.Distance(rot * Vector3.right, expected), Is.LessThan(Tolerance));
    }

    [Test]
    public void Legacy_plus_90_yaw_puts_minus_X_on_target_blunt_side_forward()
    {
        Vector3 direction = new Vector3(1f, 0f, 1f).normalized;
        Quaternion legacy = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 90f, 0f);
        Quaternion fixedRot = VectorUtils.UeXForwardLookRotation(direction);
        Assert.That(Vector3.Dot(legacy * Vector3.right, direction), Is.LessThan(-0.9f));
        Assert.That(Vector3.Dot(fixedRot * Vector3.right, direction), Is.GreaterThan(0.99f));
    }
}