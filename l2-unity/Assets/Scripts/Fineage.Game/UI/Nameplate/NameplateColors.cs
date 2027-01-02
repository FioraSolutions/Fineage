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

    /// <summary>
    /// Interlude <c>DetailStatusWnd.uc</c> criminal-rate name tint: wire <c>karma</c> as
    /// <c>CriminalRate</c>, clamp to 255, then <c>CrimRate = Clamp(CrimRate, 100 + CrimRate/16, 255)</c>
    /// (integer division), RGB <c>(255, 255 - CrimRate, 255 - CrimRate)</c>.
    /// Source: <c>l2-unity/docs/interlude-ref/scripts/Interface.u/DetailStatusWnd.uc</c> lines 295–308.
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

        int crimRate = karma;
        if (crimRate > 255)
            crimRate = 255;
        if (crimRate > 0)
        {
            int crimFloor = 100 + crimRate / 16;
            crimRate = Mathf.Clamp(crimRate, crimFloor, 255);
        }

        r = 255;
        g = (byte)(255 - crimRate);
        b = (byte)(255 - crimRate);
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