using UnityEngine;

/// <summary>
/// Fixed UE-to-Unity axis mapping for LineageWeapons mesh nodes, derived once from
/// comparing long_sword_m00_wp.psk (UE +X tip) against Unity's imported FBX mesh (Unity -X tip,
/// right-handed FBX -> left-handed Unity X-negation).
/// Uses a proper 180-degree Y rotation (det = +1) so back-face culling stays outward.
/// </summary>
public static class WeaponGlowAxis
{
    public static readonly Quaternion UeToUnityRotation = Quaternion.Euler(0f, 180f, 0f);
    public static readonly Matrix4x4 UeToUnityMatrix = Matrix4x4.Rotate(UeToUnityRotation);

    public static Vector3 UeMetersToUnity(Vector3 ueMeters)
    {
        return UeToUnityMatrix.MultiplyPoint3x4(ueMeters);
    }

    public static Vector3 UeUuToUnityMeters(Vector3 ueUu)
    {
        return UeMetersToUnity(ueUu * L2WorldUnits.UuToUnity);
    }

    /// <summary>
    /// Computes shell local pose in UE meters (before axis matrix) and in Unity weapon-mesh local space.
    /// </summary>
    public static void ComputeShellPose(
        Vector3 ueScale,
        Vector3 ueOffset,
        out Vector3 uePosMeters,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        // Unproven: offset * scale keeps current behaviour and puts start of shell at -1.9 UU on swords 1 and 2.
        uePosMeters = Vector3.Scale(ueOffset, ueScale) * L2WorldUnits.UuToUnity;
        unityLocalPosition = UeMetersToUnity(uePosMeters);
        unityLocalRotation = UeToUnityRotation;
        unityLocalScale = ueScale;
    }

    public static void ComputeEffectPose(
        Vector3 ueEffectOffset,
        float ueEffectScale,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        unityLocalPosition = UeUuToUnityMeters(ueEffectOffset);
        unityLocalRotation = UeToUnityRotation;
        unityLocalScale = new Vector3(ueEffectScale, ueEffectScale, ueEffectScale);
    }
}
