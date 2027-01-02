using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Single row from retail Interlude Env.int [EnchantEffect] (Enchant0..Enchant20 or unnumbered Enchant fallback).
/// Stores exact byte values plus Opacity and Num verbatim.
/// </summary>
public readonly struct EnchantEffectRow
{
    public readonly int Level;
    public readonly byte R1;
    public readonly byte G1;
    public readonly byte B1;
    public readonly byte R2;
    public readonly byte G2;
    public readonly byte B2;
    public readonly float Opacity;
    public readonly float Num;

    public EnchantEffectRow(
        int level,
        byte r1,
        byte g1,
        byte b1,
        byte r2,
        byte g2,
        byte b2,
        float opacity,
        float num)
    {
        Level = level;
        R1 = r1;
        G1 = g1;
        B1 = b1;
        R2 = r2;
        G2 = g2;
        B2 = b2;
        Opacity = opacity;
        Num = num;
    }

    public Color Color1 => new Color(R1 / 255f, G1 / 255f, B1 / 255f, 1f);
    public Color Color2 => new Color(R2 / 255f, G2 / 255f, B2 / 255f, 1f);
}

public readonly struct EnchantEffectModulationResult
{
    public readonly Color Color1;
    public readonly Color Color2;
    public readonly float ShellOpacityScale;
    public readonly float EffectCountScale;

    public EnchantEffectModulationResult(Color color1, Color color2, float shellOpacityScale, float effectCountScale)
    {
        Color1 = color1;
        Color2 = color2;
        ShellOpacityScale = shellOpacityScale;
        EffectCountScale = effectCountScale;
    }
}

/// <summary>
/// Single decision point for how Env.int [EnchantEffect] fields modulate the shell and c_u effects.
/// </summary>
public static class EnchantEffectModulation
{
    // Unproven: local Engine.dll is Themida-encrypted so runtime readers of Opacity and Num
    // cannot be disassembled statically. Pre-FIN-482 ItemEnchantGlowView applied Opacity to the
    // mesh aura material; Num is stored verbatim on EnchantEffectRow. Weapon c_u prefabs keep
    // authored UC emission until a proven Num consumer is identified.
    public static EnchantEffectModulationResult Resolve(EnchantEffectRow row)
    {
        return new EnchantEffectModulationResult(
            row.Color1,
            row.Color2,
            Mathf.Clamp01(row.Opacity),
            1f);
    }
}

/// <summary>
/// Parses and holds a verbatim copy of retail Interlude Env.int [EnchantEffect].
/// Replaces EnchantGlow_interlude.txt and its invented intensity column.
/// </summary>
public static class EnchantEffectTable
{
    public const int MaxExplicitLevel = 20;

    static int _enchantMeshShow = 4;
    static int _enchantEffectShow = 7;
    static string _cubeTexName = "LineageEffectsTextures.Etc.Enchant_Aura001_Shader01";
    static string _heroWeaponTex = "LineageEffectsTextures.Hero.Hero_Aura001_Shader01";
    static string _heroAuraTex = "LineageEffectsTextures.Hero.Hero_Aura000_Shader00";
    static string _heroAuraMesh = "LineageWeapons.rangesample";

    static readonly Dictionary<int, EnchantEffectRow> _rows = new Dictionary<int, EnchantEffectRow>();
    static EnchantEffectRow _fallbackRow;
    static bool _hasFallback;
    static bool _loaded;

    public static int EnchantMeshShow
    {
        get { EnsureLoaded(); return _enchantMeshShow; }
    }

    public static int EnchantEffectShow
    {
        get { EnsureLoaded(); return _enchantEffectShow; }
    }

    public static string CubeTexName
    {
        get { EnsureLoaded(); return _cubeTexName; }
    }

    public static string HeroWeaponTex
    {
        get { EnsureLoaded(); return _heroWeaponTex; }
    }

    public static string HeroAuraTex
    {
        get { EnsureLoaded(); return _heroAuraTex; }
    }

    public static string HeroAuraMesh
    {
        get { EnsureLoaded(); return _heroAuraMesh; }
    }

    public static EnchantEffectRow FallbackRow
    {
        get { EnsureLoaded(); return _fallbackRow; }
    }

    public static bool TryLoadFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return false;
        LoadText(File.ReadAllText(path));
        return _rows.Count > 0;
    }

    public static void LoadText(string text)
    {
        _rows.Clear();
        _hasFallback = false;
        _fallbackRow = default;
        _enchantMeshShow = 4;
        _enchantEffectShow = 7;
        _cubeTexName = string.Empty;
        _heroWeaponTex = string.Empty;
        _heroAuraTex = string.Empty;
        _heroAuraMesh = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            _loaded = true;
            return;
        }

        bool inSection = false;
        bool sawAnySection = false;
        using (var reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#')
                    continue;

                if (trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
                {
                    sawAnySection = true;
                    inSection = string.Equals(trimmed, "[EnchantEffect]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (sawAnySection && !inSection)
                    continue;

                int eq = trimmed.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = trimmed.Substring(0, eq).Trim();
                string val = trimmed.Substring(eq + 1).Trim();

                if (string.Equals(key, "EnchantMeshShow", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                        _enchantMeshShow = v;
                }
                else if (string.Equals(key, "EnchantEffectShow", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                        _enchantEffectShow = v;
                }
                else if (string.Equals(key, "CubeTexName", StringComparison.OrdinalIgnoreCase))
                {
                    _cubeTexName = val;
                }
                else if (string.Equals(key, "HeroWeaponTex", StringComparison.OrdinalIgnoreCase))
                {
                    _heroWeaponTex = val;
                }
                else if (string.Equals(key, "HeroAuraTex", StringComparison.OrdinalIgnoreCase))
                {
                    _heroAuraTex = val;
                }
                else if (string.Equals(key, "HeroAuraMesh", StringComparison.OrdinalIgnoreCase))
                {
                    _heroAuraMesh = val;
                }
                else if (string.Equals(key, "Enchant", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseRow(-1, val, out EnchantEffectRow row))
                    {
                        _fallbackRow = row;
                        _hasFallback = true;
                    }
                }
                else if (key.StartsWith("Enchant", StringComparison.OrdinalIgnoreCase) &&
                         int.TryParse(key.Substring("Enchant".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lvl) &&
                         lvl >= 0)
                {
                    if (TryParseRow(lvl, val, out EnchantEffectRow row))
                        _rows[lvl] = row;
                }
            }
        }

        _loaded = true;
    }

    public static bool TryGetRow(int level, out EnchantEffectRow row)
    {
        EnsureLoaded();
        if (level < 0)
        {
            row = default;
            return false;
        }

        if (level <= MaxExplicitLevel && _rows.TryGetValue(level, out row))
            return true;

        if (level > MaxExplicitLevel && _hasFallback)
        {
            row = _fallbackRow;
            return true;
        }

        if (_rows.TryGetValue(level, out row))
            return true;

        row = default;
        return false;
    }

    static void EnsureLoaded()
    {
        if (!_loaded)
            LoadText(DefaultEnvText);
    }

    static bool TryParseRow(int level, string raw, out EnchantEffectRow row)
    {
        row = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string inner = raw.Trim();
        if (inner.StartsWith("(", StringComparison.Ordinal) && inner.EndsWith(")", StringComparison.Ordinal))
            inner = inner.Substring(1, inner.Length - 2);

        byte r1 = 0, g1 = 0, b1 = 0, r2 = 0, g2 = 0, b2 = 0;
        float opacity = 0f, num = 0f;
        int found = 0;

        string[] parts = inner.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            int eq = part.IndexOf('=');
            if (eq <= 0)
                continue;
            string k = part.Substring(0, eq).Trim();
            string v = part.Substring(eq + 1).Trim();

            if (string.Equals(k, "R1", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vr1)) { r1 = vr1; found++; }
            else if (string.Equals(k, "G1", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vg1)) { g1 = vg1; found++; }
            else if (string.Equals(k, "B1", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vb1)) { b1 = vb1; found++; }
            else if (string.Equals(k, "R2", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vr2)) { r2 = vr2; found++; }
            else if (string.Equals(k, "G2", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vg2)) { g2 = vg2; found++; }
            else if (string.Equals(k, "B2", StringComparison.OrdinalIgnoreCase) && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte vb2)) { b2 = vb2; found++; }
            else if (string.Equals(k, "Opacity", StringComparison.OrdinalIgnoreCase) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float vop)) { opacity = vop; found++; }
            else if (string.Equals(k, "Num", StringComparison.OrdinalIgnoreCase) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float vnum)) { num = vnum; found++; }
        }

        if (found < 6)
            return false;

        row = new EnchantEffectRow(level, r1, g1, b1, r2, g2, b2, opacity, num);
        return true;
    }

    public const string DefaultEnvText =
@"[EnchantEffect]
CubeTexName=LineageEffectsTextures.Etc.Enchant_Aura001_Shader01
HeroWeaponTex=LineageEffectsTextures.Hero.Hero_Aura001_Shader01
HeroAuraTex=LineageEffectsTextures.Hero.Hero_Aura000_Shader00
HeroAuraMesh=LineageWeapons.rangesample

EnchantMeshShow=4
EnchantEffectShow=7

Enchant0=(R1=0,G1=10,B1=20,R2=0,G2=0,B2=30,Opacity=0.1,Num=0.1)
Enchant1=(R1=0,G1=10,B1=20,R2=0,G2=0,B2=30,Opacity=0.1,Num=0.1)
Enchant2=(R1=0,G1=10,B1=20,R2=0,G2=0,B2=30,Opacity=0.1,Num=0.1)
Enchant3=(R1=0,G1=10,B1=20,R2=0,G2=0,B2=30,Opacity=0.1,Num=0.1)

Enchant4=(R1=30,G1=30,B1=40,R2=20,G2=20,B2=30,Opacity=0.1,Num=0.1)
Enchant5=(R1=35,G1=45,B1=60,R2=25,G2=35,B2=50,Opacity=0.1,Num=0.1)
Enchant6=(R1=35,G1=65,B1=90,R2=25,G2=55,B2=75,Opacity=0.1,Num=0.1)

Enchant7=(R1=40,G1=87,B1=126,R2=30,G2=70,B2=110,Opacity=0.4,Num=0.3)
Enchant8=(R1=30,G1=80,B1=135,R2=20,G2=60,B2=120,Opacity=0.5,Num=0.6)
Enchant9=(R1=20,G1=70,B1=145,R2=10,G2=50,B2=130,Opacity=0.6,Num=0.7)

Enchant10=(R1=10,G1=60,B1=160,R2=0,G2=45,B2=140,Opacity=0.7,Num=0.8)
Enchant11=(R1=0,G1=50,B1=180,R2=0,G2=44,B2=155,Opacity=0.8,Num=0.9)
Enchant12=(R1=0,G1=40,B1=200,R2=0,G2=43,B2=170,Opacity=0.9,Num=1)
Enchant13=(R1=0,G1=30,B1=220,R2=0,G2=42,B2=185,Opacity=1,Num=1)
Enchant14=(R1=0,G1=30,B1=240,R2=0,G2=41,B2=200,Opacity=1,Num=1)
Enchant15=(R1=0,G1=30,B1=255,R2=0,G2=40,B2=215,Opacity=1,Num=1)

Enchant16=(R1=160,G1=20,B1=20,R2=130,G2=10,B2=0,Opacity=1,Num=1)
Enchant17=(R1=180,G1=10,B1=10,R2=140,G2=0,B2=0,Opacity=1,Num=1)
Enchant18=(R1=200,G1=0,B1=0,R2=180,G2=0,B2=0,Opacity=1,Num=1)
Enchant19=(R1=210,G1=0,B1=0,R2=188,G2=0,B2=0,Opacity=1,Num=1)
Enchant20=(R1=220,G1=0,B1=0,R2=195,G2=0,B2=0,Opacity=1,Num=1)

Enchant=(R1=220,G1=0,B1=0,R2=195,G2=0,B2=0,Opacity=1,Num=1)
";
}
