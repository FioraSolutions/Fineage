/// <summary>
/// TargetStatusWnd name colour: retail uses <c>SetNameWithColor</c> only on the attackable HP-bar branch;
/// merchants, self, and other peaceful targets keep default white <c>SetName</c> styling.
/// </summary>
public static class TargetNameColorResolver
{
    /// <summary>Sentinel: no server <c>MyTargetSelected</c> colour hint — use stored hex on <see cref="TargetData"/>.</summary>
    public const int NoServerColorHint = int.MinValue;

    /// <summary>
    /// Resolves the UserName label colour for <see cref="TargetWindow"/>.
    /// When <paramref name="serverColorHint"/> is <see cref="NoServerColorHint"/>, returns <paramref name="storedHex"/>.
    /// Otherwise applies the nwindow seven-band table for attackable targets and white for peaceful targets.
    /// </summary>
    public static string ResolveHex(
        TargetData target,
        int serverColorHint,
        string storedHex,
        int playerLevelAtSelection,
        int targetLevelAtSelection)
    {
        if (target == null)
            return InterludeTargetNameColor.DefaultWhite;

        if (serverColorHint == NoServerColorHint)
            return string.IsNullOrEmpty(storedHex) ? InterludeTargetNameColor.DefaultWhite : storedHex;

        if (!TargetWindow.ShouldApplyLevelDiffNameColor(target))
            return InterludeTargetNameColor.DefaultWhite;

        if (serverColorHint == 0)
        {
            if (playerLevelAtSelection > 0 &&
                targetLevelAtSelection > 0 &&
                playerLevelAtSelection == targetLevelAtSelection)
            {
                int liveDiff = LivePlayerMinusTargetLevel(target);
                if (liveDiff != int.MinValue)
                    return InterludeTargetNameColor.GetHexFromLevelDiff(liveDiff);
            }

            return InterludeTargetNameColor.DefaultWhite;
        }

        int diff = serverColorHint;
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        int playerLevelNow = player?.Stats != null ? player.Stats.Level : 0;
        if (playerLevelAtSelection > 0 && playerLevelNow > 0)
            diff = serverColorHint + (playerLevelNow - playerLevelAtSelection);

        return InterludeTargetNameColor.GetHexFromLevelDiff(diff);
    }

    static int LivePlayerMinusTargetLevel(TargetData target)
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        Entity entity = target.GetEntity();
        if (player?.Stats == null || entity?.Stats == null || entity.Stats.Level <= 0)
            return int.MinValue;
        return player.Stats.Level - entity.Stats.Level;
    }
}