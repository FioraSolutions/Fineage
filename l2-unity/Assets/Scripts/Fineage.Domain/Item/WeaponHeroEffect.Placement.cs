using UnityEngine;

public static partial class WeaponHeroEffect
{
    /// <summary>
    /// Interlude weapongrp <c>junk1A</c>/<c>junk1B</c> hero effect attachment in UE weapon space
    /// (X = along blade, Y = width, Z = thickness), same axis convention as enchant <c>junk2A</c> offsets.
    /// </summary>
    public static void ComputeAnchorLocalPose(
        WeaponHeroAttach attach,
        Vector3 lengthAxis,
        Vector3 widthAxis,
        Vector3 thicknessAxis,
        out Vector3 localPosition,
        out Quaternion localRotation,
        out Vector3 localScale)
    {
        lengthAxis = lengthAxis.sqrMagnitude > 1e-10f ? lengthAxis.normalized : Vector3.right;
        widthAxis = widthAxis.sqrMagnitude > 1e-10f ? widthAxis.normalized : Vector3.up;
        thicknessAxis = thicknessAxis.sqrMagnitude > 1e-10f ? thicknessAxis.normalized : Vector3.forward;

        localRotation = Quaternion.FromToRotation(Vector3.right, lengthAxis);
        localPosition = EnchantGlow.MapUeWeaponOffsetToLocal(
            attach.OffsetX,
            attach.OffsetY,
            attach.OffsetZ,
            lengthAxis,
            widthAxis,
            thicknessAxis);

        float sx = attach.ScaleX != 0f ? attach.ScaleX : 1f;
        float sy = attach.ScaleY != 0f ? attach.ScaleY : 1f;
        localScale = new Vector3(sx, sy, sy);
    }

    public static bool TryComputeAnchorLocalPose(
        WeaponHeroAttach attach,
        Transform weaponRoot,
        out Vector3 localPosition,
        out Quaternion localRotation,
        out Vector3 localScale)
    {
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        localScale = Vector3.one;

        if (weaponRoot == null)
            return false;

        if (!EnchantGlow.TryGetWeaponBladeAxes(
                weaponRoot,
                out Vector3 lengthAxis,
                out Vector3 widthAxis,
                out Vector3 thicknessAxis))
        {
            localPosition = new Vector3(
                attach.OffsetX * UuToMeters,
                attach.OffsetY * UuToMeters,
                attach.OffsetZ * UuToMeters);
            float sx = attach.ScaleX != 0f ? attach.ScaleX : 1f;
            float sy = attach.ScaleY != 0f ? attach.ScaleY : 1f;
            localScale = new Vector3(sx, sy, sy);
            return false;
        }

        ComputeAnchorLocalPose(
            attach,
            lengthAxis,
            widthAxis,
            thicknessAxis,
            out localPosition,
            out localRotation,
            out localScale);
        return true;
    }
}