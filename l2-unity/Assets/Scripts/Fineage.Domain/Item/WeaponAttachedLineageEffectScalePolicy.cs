using UnityEngine;

/// <summary>
/// L2 weapon-attached LineageEffects (hero <c>e_u092_*</c>, enchant <c>c_u*</c>) multiply sprite/mesh
/// particle size by the transform <see cref="Transform.lossyScale"/> chain in the L2 FX shaders.
/// Weapongrp DrawScale belongs on the effect anchor only; extra weapon-hierarchy world scale must not
/// inflate emitters (same compensation pattern as abnormal BigHead effects on scaled bones).
/// </summary>
public static class WeaponAttachedLineageEffectScalePolicy
{
    /// <summary>
    /// Upper bound on world sprite diameter for weapon-attached emitters (e_u092 Ticks ~1 UU half-extent).
    /// Regression guard for #2832 CharSelect “human-sized” quads.
    /// </summary>
    public const float MaxAttachedSpriteWorldDiameterMeters = 0.35f;

    /// <summary>
    /// Upper bound on world mesh extent (RayMesh / wispray01-class) on a weapon attachment.
    /// </summary>
    public const float MaxAttachedMeshWorldExtentMeters = 1.25f;

    /// <summary>
    /// Converts weapongrp DrawScale into anchor <see cref="Transform.localScale"/> so anchor world lossy
    /// scale equals <paramref name="authoredDrawScale"/> given <paramref name="weaponRoot"/> lossy scale.
    /// </summary>
    public static Vector3 AnchorLocalScaleFromAuthoredDrawScale(Transform weaponRoot, Vector3 authoredDrawScale)
    {
        if (weaponRoot == null)
            return authoredDrawScale;

        Vector3 weaponLossy = weaponRoot.lossyScale;
        return new Vector3(
            authoredDrawScale.x / SafePositive(weaponLossy.x),
            authoredDrawScale.y / SafePositive(weaponLossy.y),
            authoredDrawScale.z / SafePositive(weaponLossy.z));
    }

    public static Vector3 AnchorLocalScaleFromAuthoredDrawScale(Transform weaponRoot, float uniformAuthoredDrawScale)
    {
        float u = uniformAuthoredDrawScale;
        return AnchorLocalScaleFromAuthoredDrawScale(weaponRoot, new Vector3(u, u, u));
    }

    static float SafePositive(float axis)
    {
        float a = Mathf.Abs(axis);
        return a > 1e-6f ? a : 1f;
    }
}