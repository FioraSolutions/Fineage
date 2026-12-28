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
    public static string ResolveHex(TargetData target, int serverColorHint, string storedHex)
    {
        if (target == null)
            return InterludeTargetNameColor.DefaultWhite;

        if (serverColorHint == NoServerColorHint)
            return string.IsNullOrEmpty(storedHex) ? InterludeTargetNameColor.DefaultWhite : storedHex;

        if (!TargetWindow.ShouldApplyLevelDiffNameColor(target))
            return InterludeTargetNameColor.DefaultWhite;

        int diff = ResolveLevelDiff(target, serverColorHint);
        return InterludeTargetNameColor.GetHexFromLevelDiff(diff);
    }

    /// <summary>
    /// True when retail <c>TargetStatusWnd.uc</c> would call <c>SetNameWithColor</c> (attackable target on the HP-bar branch).
    /// Peaceful NPCs use <c>identity.IsHideHpBar</c> / hidden HP bar; monsters and attackable pawns show the bar and tinted name.
    /// </summary>
    public static bool UsesServerLevelDiffColor(TargetData target, int serverColorHint)
    {
        return serverColorHint != NoServerColorHint &&
               target != null &&
               TargetWindow.ShouldApplyLevelDiffNameColor(target);
    }

    static int ResolveLevelDiff(TargetData target, int serverColorHint)
    {
        var player = DomainPacketServices.LocalPlayer;
        Entity entity = target.GetEntity();
        if (player != null &&
            player.Stats != null &&
            entity != null &&
            entity.Stats != null &&
            player.Stats.Level > 0 &&
            entity.Stats.Level > 0)
        {
            return player.Stats.Level - entity.Stats.Level;
        }

        return serverColorHint;
    }
}