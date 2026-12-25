using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Per-hand weapon enchant glow data from retail Interlude weapongrp_interlude.txt.
/// All vectors are stored verbatim in UE2 coordinates (Unreal Units).
/// </summary>
[Serializable]
public readonly struct WeaponGlowHandSpec
{
    public readonly string ShellMesh;
    public readonly Vector3 ShellScale;
    public readonly Vector3 ShellOffset;
    public readonly string EffectName;
    public readonly Vector3 EffectOffset;
    public readonly float EffectScale;
    public readonly float EffectParam5;

    public WeaponGlowHandSpec(
        string shellMesh,
        Vector3 shellScale,
        Vector3 shellOffset,
        string effectName,
        Vector3 effectOffset,
        float effectScale,
        float effectParam5)
    {
        ShellMesh = shellMesh ?? string.Empty;
        ShellScale = shellScale;
        ShellOffset = shellOffset;
        EffectName = effectName ?? string.Empty;
        EffectOffset = effectOffset;
        EffectScale = effectScale;
        EffectParam5 = effectParam5;
    }

    public bool HasShellMesh => IsValidAssetName(ShellMesh);
    public bool HasEffectName => IsValidAssetName(EffectName);

    public static bool IsValidAssetName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
            return false;
        return value != "0" && value != "[None]" && value != "[0]";
    }
}

/// <summary>
/// Whole-weapon enchant glow specification parsed from one row of Weapongrp_interlude.txt.
/// </summary>
[Serializable]
public readonly struct WeaponGlowSpec
{
    // 0-based column indices in Weapongrp_interlude.txt
    public const int ColId = 1;
    public const int ColIsHero = 56;
    public const int ColEffA = 58;
    public const int ColEffB = 59;
    public const int ColJunk1A0 = 60;
    public const int ColJunk1B0 = 65;
    public const int ColRangeA = 70;
    public const int ColRangeB = 71;
    public const int ColJunk2A0 = 72;
    public const int ColJunk2B0 = 78;

    public readonly int ItemId;
    public readonly bool IsHero;
    public readonly WeaponGlowHandSpec Right;
    public readonly WeaponGlowHandSpec Left;

    public WeaponGlowSpec(int itemId, bool isHero, WeaponGlowHandSpec right, WeaponGlowHandSpec left)
    {
        ItemId = itemId;
        IsHero = isHero;
        Right = right;
        Left = left;
    }

    public static WeaponGlowSpec None => default;

    public WeaponGlowHandSpec PickHand(bool leftHand)
    {
        if (leftHand && (Left.HasShellMesh || Left.HasEffectName))
            return Left;
        return Right;
    }

    /// <summary>
    /// Parses weapongrp_interlude.txt row:
    /// - One mesh (rangeB empty): junk2A = [scale XYZ, offset XYZ].
    /// - Two meshes (rangeB set): junk2A = [scale A XYZ, scale B XYZ], junk2B = [offset A XYZ, offset B XYZ].
    /// - Effects: junk1A (hand A) and junk1B (hand B) = [offset XYZ, scale, param5].
    /// </summary>
    public static bool TryParseInterludeRow(string[] cols, out WeaponGlowSpec spec)
    {
        spec = None;
        if (cols == null || cols.Length <= ColJunk2B0 + 5)
            return false;

        int itemId = 0;
        int.TryParse(Cell(cols, ColId), NumberStyles.Integer, CultureInfo.InvariantCulture, out itemId);

        bool isHero = int.TryParse(Cell(cols, ColIsHero), NumberStyles.Integer, CultureInfo.InvariantCulture, out int heroVal)
            && heroVal > 0;

        string rangeA = Clean(Cell(cols, ColRangeA));
        string rangeB = Clean(Cell(cols, ColRangeB));
        bool twoMeshes = WeaponGlowHandSpec.IsValidAssetName(rangeB);

        Vector3 scaleA = new Vector3(
            ParseFloat(Cell(cols, ColJunk2A0), 0f),
            ParseFloat(Cell(cols, ColJunk2A0 + 1), 0f),
            ParseFloat(Cell(cols, ColJunk2A0 + 2), 0f));

        Vector3 offsetA;
        Vector3 scaleB = Vector3.zero;
        Vector3 offsetB = Vector3.zero;

        if (twoMeshes)
        {
            scaleB = new Vector3(
                ParseFloat(Cell(cols, ColJunk2A0 + 3), 0f),
                ParseFloat(Cell(cols, ColJunk2A0 + 4), 0f),
                ParseFloat(Cell(cols, ColJunk2A0 + 5), 0f));
            offsetA = new Vector3(
                ParseFloat(Cell(cols, ColJunk2B0), 0f),
                ParseFloat(Cell(cols, ColJunk2B0 + 1), 0f),
                ParseFloat(Cell(cols, ColJunk2B0 + 2), 0f));
            offsetB = new Vector3(
                ParseFloat(Cell(cols, ColJunk2B0 + 3), 0f),
                ParseFloat(Cell(cols, ColJunk2B0 + 4), 0f),
                ParseFloat(Cell(cols, ColJunk2B0 + 5), 0f));
        }
        else
        {
            offsetA = new Vector3(
                ParseFloat(Cell(cols, ColJunk2A0 + 3), 0f),
                ParseFloat(Cell(cols, ColJunk2A0 + 4), 0f),
                ParseFloat(Cell(cols, ColJunk2A0 + 5), 0f));
        }

        string effA = Clean(Cell(cols, ColEffA));
        string effB = Clean(Cell(cols, ColEffB));

        Vector3 effOffsetA = new Vector3(
            ParseFloat(Cell(cols, ColJunk1A0), 0f),
            ParseFloat(Cell(cols, ColJunk1A0 + 1), 0f),
            ParseFloat(Cell(cols, ColJunk1A0 + 2), 0f));
        float effScaleA = ParseFloat(Cell(cols, ColJunk1A0 + 3), 0f);
        float effParam5A = ParseFloat(Cell(cols, ColJunk1A0 + 4), 0f);

        Vector3 effOffsetB = new Vector3(
            ParseFloat(Cell(cols, ColJunk1B0), 0f),
            ParseFloat(Cell(cols, ColJunk1B0 + 1), 0f),
            ParseFloat(Cell(cols, ColJunk1B0 + 2), 0f));
        float effScaleB = ParseFloat(Cell(cols, ColJunk1B0 + 3), 0f);
        float effParam5B = ParseFloat(Cell(cols, ColJunk1B0 + 4), 0f);

        var right = new WeaponGlowHandSpec(rangeA, scaleA, offsetA, effA, effOffsetA, effScaleA, effParam5A);
        var left = new WeaponGlowHandSpec(rangeB, scaleB, offsetB, effB, effOffsetB, effScaleB, effParam5B);

        spec = new WeaponGlowSpec(itemId, isHero, right, left);
        return true;
    }

    static string Cell(string[] cols, int index)
    {
        if (index < 0 || index >= cols.Length)
            return null;
        string s = cols[index];
        return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }

    static string Clean(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return string.Empty;
        string t = s.Trim();
        if (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']')
            t = t.Substring(1, t.Length - 2).Trim();
        return t;
    }

    static float ParseFloat(string s, float fallback)
    {
        if (string.IsNullOrWhiteSpace(s))
            return fallback;
        return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
            ? v
            : fallback;
    }
}
