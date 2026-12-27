using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

public static partial class EnchantGlow
{
    public const string DefaultLevels = @"# Retail Interlude Env.int [EnchantEffect] enchant glow table (EnchantMeshShow=4, EnchantEffectShow=7).
# Format (10-col): kind  level  r1  g1  b1  r2  g2  b2  opacity  num  intensity
# Legacy (6-col):  kind  level  r   g   b   intensity
# RGB/Opacity/Num are exact retail Env.int values; intensity compensates Unity Linear URP vs UE2 sRGB additive blending
# so +4..+6 are clearly visible progressive pale-blue mesh auras (no particles), +7 turns on wispy streaks/particles,
# +8..+15 ramp strongly into vivid royal blue, and +16..+20+ burn deep crimson red.
weapon 4  0.1176 0.1176 0.1569  0.0784 0.0784 0.1176  0.10 0.10 3.20
weapon 5  0.1373 0.1765 0.2353  0.0980 0.1373 0.1961  0.10 0.10 2.60
weapon 6  0.1373 0.2549 0.3529  0.0980 0.2157 0.2941  0.10 0.10 2.15
weapon 7  0.1569 0.3412 0.4941  0.1176 0.2745 0.4314  0.40 0.30 1.90
weapon 8  0.1176 0.3137 0.5294  0.0784 0.2353 0.4706  0.50 0.60 1.88
weapon 9  0.0784 0.2745 0.5686  0.0392 0.1961 0.5098  0.60 0.70 1.85
weapon 10 0.0392 0.2353 0.6275  0.0000 0.1765 0.5490  0.70 0.80 1.82
weapon 11 0.0000 0.1961 0.7059  0.0000 0.1725 0.6078  0.80 0.90 1.78
weapon 12 0.0000 0.1569 0.7843  0.0000 0.1686 0.6667  0.90 1.00 1.74
weapon 13 0.0000 0.1176 0.8627  0.0000 0.1647 0.7255  1.00 1.00 1.70
weapon 14 0.0000 0.1176 0.9412  0.0000 0.1608 0.7843  1.00 1.00 1.66
weapon 15 0.0000 0.1176 1.0000  0.0000 0.1569 0.8431  1.00 1.00 1.62
weapon 16 0.6275 0.0784 0.0784  0.5098 0.0392 0.0000  1.00 1.00 1.65
weapon 17 0.7059 0.0392 0.0392  0.5490 0.0000 0.0000  1.00 1.00 1.72
weapon 18 0.7843 0.0000 0.0000  0.7059 0.0000 0.0000  1.00 1.00 1.78
weapon 19 0.8235 0.0000 0.0000  0.7373 0.0000 0.0000  1.00 1.00 1.84
weapon 20 0.8627 0.0000 0.0000  0.7647 0.0000 0.0000  1.00 1.00 1.90
armor 4  0.1176 0.1176 0.1569  0.0784 0.0784 0.1176  0.10 0.10 0.25
armor 5  0.1373 0.1765 0.2353  0.0980 0.1373 0.1961  0.10 0.10 0.28
armor 6  0.1373 0.2549 0.3529  0.0980 0.2157 0.2941  0.10 0.10 0.32
armor 7  0.1569 0.3412 0.4941  0.1176 0.2745 0.4314  0.40 0.30 0.36
armor 8  0.1176 0.3137 0.5294  0.0784 0.2353 0.4706  0.50 0.60 0.40
armor 9  0.0784 0.2745 0.5686  0.0392 0.1961 0.5098  0.60 0.70 0.44
armor 10 0.0392 0.2353 0.6275  0.0000 0.1765 0.5490  0.70 0.80 0.48
armor 11 0.0000 0.1961 0.7059  0.0000 0.1725 0.6078  0.80 0.90 0.52
armor 12 0.0000 0.1569 0.7843  0.0000 0.1686 0.6667  0.90 1.00 0.56
armor 13 0.0000 0.1176 0.8627  0.0000 0.1647 0.7255  1.00 1.00 0.60
armor 14 0.0000 0.1176 0.9412  0.0000 0.1608 0.7843  1.00 1.00 0.64
armor 15 0.0000 0.1176 1.0000  0.0000 0.1569 0.8431  1.00 1.00 0.68
armor 16 0.6275 0.0784 0.0784  0.5098 0.0392 0.0000  1.00 1.00 0.72
armor 17 0.7059 0.0392 0.0392  0.5490 0.0000 0.0000  1.00 1.00 0.76
armor 18 0.7843 0.0000 0.0000  0.7059 0.0000 0.0000  1.00 1.00 0.80
armor 19 0.8235 0.0000 0.0000  0.7373 0.0000 0.0000  1.00 1.00 0.84
armor 20 0.8627 0.0000 0.0000  0.7647 0.0000 0.0000  1.00 1.00 0.88
";

    static Dictionary<string, List<EnchantGlowStyle>> _tables;

    public static void Reset()
    {
        _tables = null;
    }

    public static void LoadText(string text)
    {
        _tables = ParseLevels(text);
    }

    public static bool TryLoadFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return false;
        LoadText(File.ReadAllText(path));
        return true;
    }

    public static bool TryStyle(string kind, int level, out EnchantGlowStyle style)
    {
        style = default;
        level = Cap(level);
        if (level < EnchantMeshShow)
            return false;

        EnsureLoaded();
        string key = NormalizeKind(kind);
        if (!_tables.TryGetValue(key, out List<EnchantGlowStyle> rows) || rows == null || rows.Count == 0)
            return false;
        if (level < rows[0].Level)
            return false;

        EnchantGlowStyle chosen = rows[0];
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Level > level)
                break;
            chosen = rows[i];
        }
        style = chosen;
        return true;
    }

    public static Dictionary<string, List<EnchantGlowStyle>> ParseLevels(string text)
    {
        var tables = new Dictionary<string, List<EnchantGlowStyle>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(text))
            return tables;

        string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6)
                continue;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                continue;

            EnchantGlowStyle style;
            if (parts.Length >= 11)
            {
                if (!TryFloat(parts[2], out float r1) || !TryFloat(parts[3], out float g1) ||
                    !TryFloat(parts[4], out float b1) || !TryFloat(parts[5], out float r2) ||
                    !TryFloat(parts[6], out float g2) || !TryFloat(parts[7], out float b2) ||
                    !TryFloat(parts[8], out float opacity) || !TryFloat(parts[9], out float num) ||
                    !TryFloat(parts[10], out float intensity))
                    continue;
                style = new EnchantGlowStyle(Cap(level), r1, g1, b1, r2, g2, b2, opacity, num, intensity);
            }
            else
            {
                if (!TryFloat(parts[2], out float r) || !TryFloat(parts[3], out float g) ||
                    !TryFloat(parts[4], out float b) || !TryFloat(parts[5], out float intensity))
                    continue;
                style = new EnchantGlowStyle(Cap(level), r, g, b, intensity);
            }

            string key = NormalizeKind(parts[0]);
            if (!tables.TryGetValue(key, out List<EnchantGlowStyle> rows))
            {
                rows = new List<EnchantGlowStyle>();
                tables[key] = rows;
            }
            rows.Add(style);
        }

        foreach (List<EnchantGlowStyle> rows in tables.Values)
            rows.Sort((a, b) => a.Level.CompareTo(b.Level));
        return tables;
    }

    static void EnsureLoaded()
    {
        if (_tables == null)
            _tables = ParseLevels(DefaultLevels);
    }

    static string NormalizeKind(string kind)
    {
        if (string.IsNullOrEmpty(kind))
            return KindWeapon;
        if (kind.Equals("armor", StringComparison.OrdinalIgnoreCase) ||
            kind.Equals("shield", StringComparison.OrdinalIgnoreCase) ||
            kind.Equals("jewel", StringComparison.OrdinalIgnoreCase))
            return KindArmor;
        return KindWeapon;
    }

    static bool TryFloat(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Calibrated c_u004 particle budget per enchant level (+7..+20) for Unity Linear URP + soft-additive:
    /// +7: rate=3.5, max=8, alpha=0.45, hdr=1.80;
    /// +10: rate=5.0, max=10, alpha=0.60, hdr=2.40;
    /// +15: rate=7.0, max=14, alpha=0.75, hdr=3.00;
    /// +16..+20: rate=7.5..9.0, max=14..18, alpha=0.80..0.90, hdr=3.20..3.80.
    /// </summary>
    public static void ComputeParticleParams(
        int level,
        out float rate,
        out int maxParticles,
        out float alpha,
        out float hdr)
    {
        level = Cap(level);
        if (level < EnchantEffectShow)
        {
            rate = 0f;
            maxParticles = 0;
            alpha = 0f;
            hdr = 0f;
            return;
        }

        if (level <= 10)
        {
            float t = (level - 7) / 3f;
            rate = Lerp(3.5f, 5.0f, t);
            maxParticles = (int)Math.Round(Lerp(8f, 10f, t));
            alpha = Lerp(0.45f, 0.60f, t);
            hdr = Lerp(1.80f, 2.40f, t);
        }
        else if (level <= 15)
        {
            float t = (level - 10) / 5f;
            rate = Lerp(5.0f, 7.0f, t);
            maxParticles = (int)Math.Round(Lerp(10f, 14f, t));
            alpha = Lerp(0.60f, 0.75f, t);
            hdr = Lerp(2.40f, 3.00f, t);
        }
        else
        {
            float t = (Math.Min(level, 20) - 16) / 4f;
            rate = Lerp(7.5f, 9.0f, t);
            maxParticles = (int)Math.Round(Lerp(14f, 18f, t));
            alpha = Lerp(0.80f, 0.90f, t);
            hdr = Lerp(3.20f, 3.80f, t);
        }
    }

    static float Lerp(float a, float b, float t)
    {
        if (t < 0f) t = 0f;
        else if (t > 1f) t = 1f;
        return a + (b - a) * t;
    }
}
