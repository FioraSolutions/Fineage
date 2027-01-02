using UnityEngine;

/// <summary>
/// Fixed UE-to-Unity axis mapping for LineageWeapons mesh nodes.
///
/// Vertex-matched proof (PSK vertices vs Unity imported Mesh.vertices, see review bundle):
/// long_sword_m00_wp, short_bow_m00_wp, akat_long_bow_m00_wp, bone_dagger_m00_wp,
/// assassin_knife_m00_wp and bastard_sword_m00_wp all match with max error < 1e-5 m:
///     Unity = (-UE.x, UE.y, UE.z) * 0.019
/// This is a reflection (det = -1): only X is flipped, Y and Z are unchanged.
/// Euler(0, 180, 0) would also flip Z, which the vertices disprove.
///
/// Positions therefore use the reflection itself (a Z offset keeps its sign).
/// Rotations must stay right-handed (det = +1) so winding and culling are not inverted,
/// so each attached object gets the proper rotation that carries its own imported
/// local space into the weapon mesh local space.
/// </summary>
public static class WeaponGlowAxis
{
    /// <summary>Reflection diag(-1, 1, 1), det = -1. Used for positions only.</summary>
    public static readonly Matrix4x4 UeToUnityMatrix = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));

    /// <summary>
    /// rangesample (enchant shell) is imported with Unity vertex = UE vertex * 0.0190476 (identity,
    /// vertex matched), so placing it exactly needs the reflection diag(-1, 1, 1) as well. A reflection
    /// cannot be a Transform rotation; the shell keeps a proper rotation (identity, det = +1) so winding
    /// and Cull Back stay outward. The mesh is a geodesic sphere symmetric under 180 degrees about Y, so
    /// identity and the old Euler(0, 180, 0) give the same vertex set; the residual versus the mirrored
    /// sphere is only the 5-fold facet phase (max 2.94 UU = ~0.056 m).
    /// </summary>
    public static readonly Quaternion ShellLocalRotation = Quaternion.identity;

    /// <summary>
    /// c_u00X sprite effects convert UE (x, y, z) to Unity object space (x, z, y)
    /// (L2Fx_UcPositionToUnityMeters). The rotation taking effect space into weapon space is
    /// (x, z, y) -> (-x, y, z), i.e. 180 degrees about the axis (0, 1, 1), det = +1.
    /// </summary>
    public static readonly Quaternion EffectLocalRotation =
        new Quaternion(0f, 0.70710678f, 0.70710678f, 0f);

    public static Vector3 UeMetersToUnity(Vector3 ueMeters)
    {
        return new Vector3(-ueMeters.x, ueMeters.y, ueMeters.z);
    }

    public static Vector3 UeUuToUnityMeters(Vector3 ueUu)
    {
        return UeMetersToUnity(ueUu * L2WorldUnits.UuToUnity);
    }

    /// <summary>
    /// Computes shell local pose in UE meters (before axis mapping) and in Unity weapon-mesh local space.
    /// When <paramref name="weaponRoot"/> is set, maps weapongrp offsets through the same UE weapon blade frame
    /// as hero glow (<see cref="WeaponHeroEffect.MapUeWeaponOffsetToLocal"/>). Required for dual fists where junk2
    /// offsets are on Y/Z (e.g. Demon Splinter) and weapon width/thickness are not world Y/Z.
    /// </summary>
    public static void ComputeShellPose(
        Transform weaponRoot,
        Vector3 ueScale,
        Vector3 ueOffset,
        out Vector3 uePosMeters,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        Vector3 scaledOffsetUu = Vector3.Scale(ueOffset, ueScale);
        uePosMeters = scaledOffsetUu * L2WorldUnits.UuToUnity;
        unityLocalScale = ueScale;

        if (weaponRoot != null
            && WeaponHeroEffect.TryGetWeaponBladeAxes(
                weaponRoot,
                out Vector3 lengthAxis,
                out Vector3 widthAxis,
                out Vector3 thicknessAxis))
        {
            unityLocalPosition = WeaponHeroEffect.MapUeWeaponOffsetToLocal(
                scaledOffsetUu.x,
                scaledOffsetUu.y,
                scaledOffsetUu.z,
                lengthAxis,
                widthAxis,
                thicknessAxis);
            unityLocalRotation = Quaternion.FromToRotation(Vector3.right, lengthAxis) * ShellLocalRotation;
            return;
        }

        unityLocalPosition = UeMetersToUnity(uePosMeters);
        unityLocalRotation = ShellLocalRotation;
    }

    /// <summary>Table/domain tests without a weapon instance (reflection fallback).</summary>
    public static void ComputeShellPose(
        Vector3 ueScale,
        Vector3 ueOffset,
        out Vector3 uePosMeters,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        ComputeShellPose(null, ueScale, ueOffset, out uePosMeters, out unityLocalPosition, out unityLocalRotation, out unityLocalScale);
    }

    public static void ComputeEffectPose(
        Transform weaponRoot,
        Vector3 ueEffectOffset,
        float ueEffectScale,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        unityLocalScale = new Vector3(ueEffectScale, ueEffectScale, ueEffectScale);

        if (weaponRoot != null
            && WeaponHeroEffect.TryGetWeaponBladeAxes(
                weaponRoot,
                out Vector3 lengthAxis,
                out Vector3 widthAxis,
                out Vector3 thicknessAxis))
        {
            unityLocalPosition = WeaponHeroEffect.MapUeWeaponOffsetToLocal(
                ueEffectOffset.x,
                ueEffectOffset.y,
                ueEffectOffset.z,
                lengthAxis,
                widthAxis,
                thicknessAxis);
            Quaternion bladeToWeapon = Quaternion.FromToRotation(Vector3.right, lengthAxis);
            unityLocalRotation = bladeToWeapon * EffectLocalRotation;
            return;
        }

        unityLocalPosition = UeUuToUnityMeters(ueEffectOffset);
        unityLocalRotation = EffectLocalRotation;
    }

    /// <summary>Table/domain tests without a weapon instance (reflection fallback).</summary>
    public static void ComputeEffectPose(
        Vector3 ueEffectOffset,
        float ueEffectScale,
        out Vector3 unityLocalPosition,
        out Quaternion unityLocalRotation,
        out Vector3 unityLocalScale)
    {
        ComputeEffectPose(null, ueEffectOffset, ueEffectScale, out unityLocalPosition, out unityLocalRotation, out unityLocalScale);
    }
}
