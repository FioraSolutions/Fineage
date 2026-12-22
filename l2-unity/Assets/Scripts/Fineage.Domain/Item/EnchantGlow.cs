using System;

/// <summary>
/// Interlude enchant-glow rules: placement from weapongrp, color/opacity/particle density
/// from retail Env.int [EnchantEffect]. No per-item special cases.
/// </summary>
public static partial class EnchantGlow
{
    public const int MaxLevel = 127;

    /// <summary>Shared L2 world-unit scale via <see cref="L2WorldUnits.UuToUnity"/> (~0.01905 m/UU).</summary>
    public const float UuToMeters = L2WorldUnits.UuToUnity;

    /// <summary>Retail Env.int [EnchantEffect] EnchantMeshShow: mesh aura starts at +4.</summary>
    public const int EnchantMeshShow = 4;

    /// <summary>Retail Env.int [EnchantEffect] EnchantEffectShow: particle emitter (effA) starts at +7.</summary>
    public const int EnchantEffectShow = 7;

    /// <summary>Interlude weapongrp_interlude.txt column indices (0-based).</summary>
    public const int InterludeRangeA = 70;
    public const int InterludeRangeB = 71;
    public const int InterludeScaleAX = 72;
    /// <summary>Single-mesh (wpn_mesh_cnt == 1): junk2A[3..5] is OffsetA.</summary>
    public const int InterludeOffsetAX = 75;
    /// <summary>Dual-mesh (wpn_mesh_cnt == 2, rangeB present): junk2A[3..5] is ScaleB.</summary>
    public const int InterludeDualScaleBX = 75;
    /// <summary>Dual-mesh (wpn_mesh_cnt == 2, rangeB present): junk2B[0..2] is OffsetA.</summary>
    public const int InterludeDualOffsetAX = 78;
    public const int InterludeScaleBX = 78;
    /// <summary>Dual-mesh (wpn_mesh_cnt == 2, rangeB present): junk2B[3..5] is OffsetB.</summary>
    public const int InterludeDualOffsetBX = 81;
    public const int InterludeOffsetBX = 81;

    public const string KindWeapon = "weapon";
    public const string KindArmor = "armor";
    public const string DefaultMesh = "LineageWeapons.rangesample";

    public static int Cap(int level)
    {
        if (level < 0)
            return 0;
        if (level > MaxLevel)
            return MaxLevel;
        return level;
    }

    public static EnchantGlowPlacement PickHand(EnchantGlowPlacement right, EnchantGlowPlacement left, bool leftHand)
    {
        if (leftHand && left.Present)
            return left;
        return right;
    }
}

[Serializable]
public struct EnchantGlowPlacement
{
    public bool Present;
    public string Mesh;
    public float ScaleX;
    public float ScaleY;
    public float ScaleZ;
    public float OffsetX;
    public float OffsetY;
    public float OffsetZ;

    public static EnchantGlowPlacement None => default;

    public static EnchantGlowPlacement From(string mesh, float sx, float sy, float sz, float ox, float oy, float oz)
    {
        var placement = new EnchantGlowPlacement
        {
            Mesh = mesh ?? "",
            ScaleX = sx,
            ScaleY = sy,
            ScaleZ = sz,
            OffsetX = ox,
            OffsetY = oy,
            OffsetZ = oz
        };
        placement.Present = IsMesh(placement.Mesh);
        return placement;
    }

    public static bool IsMesh(string mesh)
    {
        if (string.IsNullOrWhiteSpace(mesh))
            return false;
        if (string.Equals(mesh, "None", StringComparison.OrdinalIgnoreCase))
            return false;
        if (mesh == "0" || mesh == "[None]" || mesh == "[0]")
            return false;
        return true;
    }
}

public readonly struct EnchantGlowStyle
{
    public readonly int Level;
    public readonly float R;
    public readonly float G;
    public readonly float B;
    public readonly float R2;
    public readonly float G2;
    public readonly float B2;
    public readonly float Opacity;
    public readonly float Num;
    public readonly float Intensity;

    public EnchantGlowStyle(int level, float r, float g, float b, float intensity)
        : this(level, r, g, b, r, g, b, 1f, 1f, intensity)
    {
    }

    public EnchantGlowStyle(
        int level,
        float r1,
        float g1,
        float b1,
        float r2,
        float g2,
        float b2,
        float opacity,
        float num,
        float intensity)
    {
        Level = level;
        R = r1;
        G = g1;
        B = b1;
        R2 = r2;
        G2 = g2;
        B2 = b2;
        Opacity = opacity;
        Num = num;
        Intensity = intensity;
    }
}
