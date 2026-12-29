/// <summary>
/// Retail Interlude C6 <c>nwindow.dll</c> <c>UIDATA_TARGET::execGetTargetNameColor</c> (0x101294e0):
/// input = player level − target level, output RGB hex (alpha ignored for UI labels).
/// </summary>
public static class InterludeTargetNameColor
{
    /// <summary>Non-attackable targets and default name styling (<c>SetName</c> without colour override).</summary>
    public const string DefaultWhite = "#ffffff";

    /// <summary>Neutral band (−2 … +2 inclusive).</summary>
    public const string NeutralBand = "#dcdcdc";

    /// <summary>Maps <paramref name="playerLevelMinusTargetLevel"/> to the seven retail colour bands.</summary>
    public static string GetHexFromLevelDiff(int playerLevelMinusTargetLevel)
    {
        int diff = playerLevelMinusTargetLevel;
        if (diff <= -9)
            return "#ff0000";
        if (diff >= -8 && diff <= -6)
            return "#ff9191";
        if (diff >= -5 && diff <= -3)
            return "#fafe91";
        if (diff >= -2 && diff <= 2)
            return NeutralBand;
        if (diff >= 3 && diff <= 5)
            return "#a2ffab";
        if (diff >= 6 && diff <= 8)
            return "#a2a8fc";
        if (diff >= 9)
            return "#0000ff";

        return NeutralBand;
    }
}