using UnityEngine;

/// <summary>
/// Interlude nameplate colours: white default, purple while PvP-flagged (Mobius <c>pvpFlag</c> 1),
/// alternating purple/white while expiring (<c>pvpFlag</c> 2), red while karma &gt; 0.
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
    public static readonly Color PkRed = new Color(1f, 0.25f, 0.25f, 1f);

    public static Color Resolve(Color defaultColor, int karma, long pvpFlag, double unscaledTimeSeconds)
    {
        if (karma > 0)
        {
            float t = Mathf.Clamp01(karma / 1000f);
            return Color.Lerp(Color.white, PkRed, Mathf.Max(0.55f, t));
        }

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