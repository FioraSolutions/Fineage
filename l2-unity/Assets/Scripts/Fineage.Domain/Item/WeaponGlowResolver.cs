using System;
using UnityEngine;

/// <summary>
/// Pure resolved state for one weapon hand at a given enchant level.
/// Views only apply this result and never make policy decisions.
/// </summary>
public readonly struct ResolvedWeaponGlow : IEquatable<ResolvedWeaponGlow>
{
    public readonly int ItemId;
    public readonly int EnchantLevel;
    public readonly bool ShowShell;
    public readonly string ShellMesh;
    public readonly Vector3 ShellScaleUe;
    public readonly Vector3 ShellOffsetUe;
    public readonly EnchantEffectRow LevelRow;
    public readonly EnchantEffectModulationResult Modulation;
    public readonly bool ShowEffect;
    public readonly string EffectName;
    public readonly string EffectResourcesPath;
    public readonly Vector3 EffectOffsetUe;
    public readonly float EffectScale;
    public readonly float EffectParam5;

    public ResolvedWeaponGlow(
        int itemId,
        int enchantLevel,
        bool showShell,
        string shellMesh,
        Vector3 shellScaleUe,
        Vector3 shellOffsetUe,
        EnchantEffectRow levelRow,
        EnchantEffectModulationResult modulation,
        bool showEffect,
        string effectName,
        string effectResourcesPath,
        Vector3 effectOffsetUe,
        float effectScale,
        float effectParam5)
    {
        ItemId = itemId;
        EnchantLevel = enchantLevel;
        ShowShell = showShell;
        ShellMesh = shellMesh ?? string.Empty;
        ShellScaleUe = shellScaleUe;
        ShellOffsetUe = shellOffsetUe;
        LevelRow = levelRow;
        Modulation = modulation;
        ShowEffect = showEffect;
        EffectName = effectName ?? string.Empty;
        EffectResourcesPath = effectResourcesPath ?? string.Empty;
        EffectOffsetUe = effectOffsetUe;
        EffectScale = effectScale;
        EffectParam5 = effectParam5;
    }

    public static ResolvedWeaponGlow None => default;

    public bool HasAny => ShowShell || ShowEffect;

    public bool Equals(ResolvedWeaponGlow other)
    {
        return ItemId == other.ItemId &&
               EnchantLevel == other.EnchantLevel &&
               ShowShell == other.ShowShell &&
               string.Equals(ShellMesh, other.ShellMesh, StringComparison.Ordinal) &&
               ShellScaleUe == other.ShellScaleUe &&
               ShellOffsetUe == other.ShellOffsetUe &&
               ShowEffect == other.ShowEffect &&
               string.Equals(EffectName, other.EffectName, StringComparison.Ordinal) &&
               string.Equals(EffectResourcesPath, other.EffectResourcesPath, StringComparison.Ordinal) &&
               EffectOffsetUe == other.EffectOffsetUe &&
               EffectScale.Equals(other.EffectScale) &&
               EffectParam5.Equals(other.EffectParam5);
    }

    public override bool Equals(object obj) => obj is ResolvedWeaponGlow other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int h = ItemId;
            h = (h * 397) ^ EnchantLevel;
            h = (h * 397) ^ (ShowShell ? 1 : 0);
            h = (h * 397) ^ (ShowEffect ? 1 : 0);
            h = (h * 397) ^ (EffectName != null ? EffectName.GetHashCode() : 0);
            return h;
        }
    }
}

/// <summary>
/// Single pure resolver deciding weapon enchant shell (+4) and effect (+7) state from
/// WeaponGlowSpec + EnchantEffectTable.
/// </summary>
public static class WeaponGlowResolver
{
    public static ResolvedWeaponGlow Resolve(WeaponGlowSpec spec, int level)
    {
        return Resolve(spec, false, level);
    }

    public static ResolvedWeaponGlow Resolve(WeaponGlowSpec spec, bool leftHand, int level)
    {
        // Hero rows (is_hero=1, ids 6611-6621) stay on the dedicated hero weapon path.
        if (spec.IsHero || level < 0)
            return ResolvedWeaponGlow.None;

        WeaponGlowHandSpec hand = spec.PickHand(leftHand);
        bool showShell = level >= EnchantEffectTable.EnchantMeshShow && hand.HasShellMesh;
        bool showEffect = level >= EnchantEffectTable.EnchantEffectShow && hand.HasEffectName;

        if (!showShell && !showEffect)
            return ResolvedWeaponGlow.None;

        EnchantEffectTable.TryGetRow(level, out EnchantEffectRow row);
        EnchantEffectModulationResult modulation = EnchantEffectModulation.Resolve(row);

        string resourcesPath = showEffect ? MapEffectToResourcesPath(hand.EffectName) : string.Empty;

        return new ResolvedWeaponGlow(
            spec.ItemId,
            level,
            showShell,
            showShell ? hand.ShellMesh : string.Empty,
            showShell ? hand.ShellScale : Vector3.zero,
            showShell ? hand.ShellOffset : Vector3.zero,
            row,
            modulation,
            showEffect,
            showEffect ? hand.EffectName : string.Empty,
            resourcesPath,
            showEffect ? hand.EffectOffset : Vector3.zero,
            showEffect ? hand.EffectScale : 0f,
            showEffect ? hand.EffectParam5 : 0f);
    }

    /// <summary>
    /// Maps LineageEffect.c_u00X -> Data/Effects/c_u00X/c_u00X.
    /// </summary>
    public static string MapEffectToResourcesPath(string lineageEffectName)
    {
        if (string.IsNullOrWhiteSpace(lineageEffectName))
            return string.Empty;
        string trimmed = lineageEffectName.Trim();
        int dot = trimmed.LastIndexOf('.');
        string shortName = dot >= 0 && dot + 1 < trimmed.Length
            ? trimmed.Substring(dot + 1)
            : trimmed;
        if (string.IsNullOrEmpty(shortName))
            return string.Empty;
        string lower = shortName.ToLowerInvariant();
        return "Data/Effects/" + lower + "/" + lower;
    }

    /// <summary>
    /// Closed-form UE2 SpriteEmitter drag displacement along one axis:
    /// x(t) = (a/k)*t + (v0 - a/k)*(1 - exp(-k*t))/k for k > 0; v0*t + 0.5*a*t^2 for k == 0.
    /// Matches L2Fx_SpriteMotion_DisplacementComponentWithDrag in L2FxSpriteMotion.hlsl.
    /// </summary>
    public static float ComputeDragDisplacementUu(float v0, float accel, float loss, float t)
    {
        if (t <= 0f)
            return 0f;
        if (loss <= 1e-6f)
            return v0 * t + 0.5f * accel * t * t;
        float vInf = accel / loss;
        return vInf * t + (v0 - vInf) * (1f - Mathf.Exp(-loss * t)) / loss;
    }
}
