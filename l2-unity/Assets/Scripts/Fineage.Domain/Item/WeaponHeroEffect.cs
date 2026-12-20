using System;
using System.Globalization;

/// <summary>
/// Interlude weapongrp hero-weapon glow: <c>is_hero</c> plus <c>effA</c>/<c>effB</c>
/// (<see cref="LineageEffect.e_u092_*"/>) and junk1A/junk1B attachment offsets (Unreal units).
/// </summary>
public readonly struct WeaponHeroAttach
{
    public float OffsetX { get; }
    public float OffsetY { get; }
    public float OffsetZ { get; }
    public float ScaleX { get; }
    public float ScaleY { get; }

    public WeaponHeroAttach(float ox, float oy, float oz, float sx, float sy)
    {
        OffsetX = ox;
        OffsetY = oy;
        OffsetZ = oz;
        ScaleX = sx;
        ScaleY = sy;
    }

    public static WeaponHeroAttach None => default;
}

public readonly struct WeaponHeroHandEffect
{
    public string LineageEffectName { get; }
    public WeaponHeroAttach Attach { get; }

    public WeaponHeroHandEffect(string lineageEffectName, WeaponHeroAttach attach)
    {
        LineageEffectName = lineageEffectName ?? string.Empty;
        Attach = attach;
    }

    public bool Present => !string.IsNullOrWhiteSpace(LineageEffectName);

    public static WeaponHeroHandEffect None => default;
}

public static partial class WeaponHeroEffect
{
    /// <summary>Interlude weapongrp_interlude.txt column indices (0-based).</summary>
    public const int InterludeIsHero = 56;
    public const int InterludeEffA = 58;
    public const int InterludeEffB = 59;
    public const int InterludeJunk1A0 = 60;
    public const int InterludeJunk1B0 = 65;

    /// <summary>
    /// Weapon-local UU from weapongrp (junk1A/B), same contract as <see cref="EnchantGlow.UuToMeters"/>
    /// and imported LineageWeapons meshes — not world static-mesh FBX scale (0.019).
    /// </summary>
    public const float UuToMeters = EnchantGlow.UuToMeters;

    public static bool TryParseInterludeRow(
        string[] cols,
        out bool isHeroWeapon,
        out WeaponHeroHandEffect right,
        out WeaponHeroHandEffect left)
    {
        isHeroWeapon = false;
        right = WeaponHeroHandEffect.None;
        left = WeaponHeroHandEffect.None;
        if (cols == null || cols.Length <= InterludeJunk1A0 + 4)
            return false;

        isHeroWeapon = ParseInt(Col(cols, InterludeIsHero), 0) != 0;
        if (!isHeroWeapon)
            return false;

        string effA = NormalizeEffectName(Col(cols, InterludeEffA));
        string effB = NormalizeEffectName(Col(cols, InterludeEffB));
        right = new WeaponHeroHandEffect(effA, ParseAttach(cols, InterludeJunk1A0));
        if (!string.IsNullOrEmpty(effB))
            left = new WeaponHeroHandEffect(effB, ParseAttach(cols, InterludeJunk1B0));
        else if (right.Present)
            left = right;

        return right.Present || left.Present;
    }

    public static WeaponHeroHandEffect PickHand(WeaponHeroHandEffect right, WeaponHeroHandEffect left, bool leftHand)
    {
        if (leftHand && left.Present)
            return left;
        return right;
    }

    /// <summary>Resources path without extension, e.g. <c>Data/Effects/e_u092_i/e_u092_i</c>.</summary>
    public static string ResourcesPrefabPath(string lineageEffectName)
    {
        string shortName = ShortClassName(lineageEffectName);
        if (string.IsNullOrEmpty(shortName))
            return string.Empty;
        return "Data/Effects/" + shortName + "/" + shortName;
    }

    public static string ShortClassName(string lineageEffectName)
    {
        if (string.IsNullOrWhiteSpace(lineageEffectName))
            return string.Empty;
        int dot = lineageEffectName.LastIndexOf('.');
        return dot >= 0 && dot < lineageEffectName.Length - 1
            ? lineageEffectName.Substring(dot + 1).Trim()
            : lineageEffectName.Trim();
    }

    static WeaponHeroAttach ParseAttach(string[] cols, int offsetIndex)
    {
        float ox = ParseFloat(Col(cols, offsetIndex), 0f);
        float oy = ParseFloat(Col(cols, offsetIndex + 1), 0f);
        float oz = ParseFloat(Col(cols, offsetIndex + 2), 0f);
        float sx = ParseFloat(Col(cols, offsetIndex + 3), 1f);
        float sy = ParseFloat(Col(cols, offsetIndex + 4), 1f);
        if (sx == 0f)
            sx = 1f;
        if (sy == 0f)
            sy = 1f;
        return new WeaponHeroAttach(ox, oy, oz, sx, sy);
    }

    static string NormalizeEffectName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        return value.Trim();
    }

    static string Col(string[] cols, int index)
    {
        return index >= 0 && index < cols.Length ? cols[index] : string.Empty;
    }

    static int ParseInt(string text, int fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;
        return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;
    }

    static float ParseFloat(string text, float fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;
        return float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
            ? value
            : fallback;
    }
}