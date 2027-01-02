using UnityEngine;

public static partial class VectorUtils
{
    /// <summary>
    /// UE2 actors/effects are X-forward; Unity is Z-forward. Yaw a Unity look-at by -90 to put local +X on the target.
    /// Fineage effects whose mesh points at local +X (etc_questguide00/01/02, hit-direction composites) all share it.
    /// </summary>
    public const float UeXForwardYawOffsetDegrees = -90f;

    /// <summary>Rotation whose local +X points horizontally along <paramref name="direction"/> (UE2 X-forward convention).</summary>
    public static Quaternion UeXForwardYaw(Vector3 direction)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat.sqrMagnitude <= 1e-8f)
            return Quaternion.identity;

        return Quaternion.LookRotation(flat.normalized, Vector3.up) *
               Quaternion.Euler(0f, UeXForwardYawOffsetDegrees, 0f);
    }

    /// <summary>
    /// Full 3D flight direction: local +X along <paramref name="direction"/> (NSkillProjectile mesh emitters).
    /// </summary>
    public static Quaternion UeXForwardLookRotation(Vector3 direction)
    {
        if (direction.sqrMagnitude <= 1e-8f)
            return Quaternion.identity;

        return Quaternion.LookRotation(direction.normalized) *
               Quaternion.Euler(0f, UeXForwardYawOffsetDegrees, 0f);
    }
}
