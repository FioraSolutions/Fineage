using UnityEngine;

/// <summary>
/// Nameplate colours: white default, purple while PvP-flagged (Mobius <c>pvpFlag</c> 1),
/// alternating purple/white while expiring (<c>pvpFlag</c> 2), PK tint while karma &gt; 0.
/// Karma wins over flag (Mobius CharInfo name colour). Blink phase follows server flag state only.
/// Entity-bound overload lives on <c>NameplateColorsEntity</c> in Assembly-CSharp.
/// </summary>
public static class NameplateColors
{
    public const int PvpFlagOff = 0;
    public const int PvpFlagSolid = 1;
    public const int PvpFlagBlink = 2;

    /// <summary>Interlude overhead toggle cadence (visual only; server chooses when flag becomes 2).</summary>
    public const float PvpFlagBlinkPeriodSeconds = 0.5f;

    public static readonly Color PurpleFlag = new Color(0.78f, 0.45f, 1f, 1f);

    const byte KarmaGradientRed = 255;
    const byte KarmaGradientLowGreenBlue = 96;
    const byte KarmaGradientHighGreenBlue = 0;
    const float KarmaGradientMaxKarma = 1000f;

    /// <summary>
    /// Nikita's chosen karma gradient <c>(255, 96, 96) -&gt; (255, 0, 0)</c>, not proven to match
    /// the original <c>Engine.dll</c> formula. <c>karma &lt;= 0</c> is not PK; otherwise
    /// <c>t = Clamp01(karma / 1000)</c> and GB channels lerp from 96 down to 0.
    /// </summary>
    public static bool TryResolveKarmaRgb(int karma, out byte r, out byte g, out byte b)
    {
        if (karma <= 0)
        {
            r = 0;
            g = 0;
            b = 0;
            return false;
        }

        float t = Mathf.Clamp01(karma / KarmaGradientMaxKarma);
        byte gb = (byte)Mathf.RoundToInt(Mathf.Lerp(KarmaGradientLowGreenBlue, KarmaGradientHighGreenBlue, t));
        r = KarmaGradientRed;
        g = gb;
        b = gb;
        return true;
    }

    public static Color Resolve(Color defaultColor, int karma, long pvpFlag, double unscaledTimeSeconds)
    {
        if (karma > 0 && TryResolveKarmaRgb(karma, out byte r, out byte g, out byte b))
            return new Color32(r, g, b, 255);

        if (pvpFlag == PvpFlagOff)
            return defaultColor;
        if (pvpFlag == PvpFlagSolid)
            return PurpleFlag;
        if (pvpFlag == PvpFlagBlink)
            return BlinkPhasePurple(unscaledTimeSeconds) ? PurpleFlag : defaultColor;

        Debug.LogError("[NameplateColors] invalid PvpFlag=" + pvpFlag + " (expected 0, 1, or 2).");
        return defaultColor;
    }

    internal static bool BlinkPhasePurple(double unscaledTimeSeconds)
    {
        int phase = Mathf.FloorToInt((float)(unscaledTimeSeconds / PvpFlagBlinkPeriodSeconds));
        return (phase & 1) == 0;
    }
}