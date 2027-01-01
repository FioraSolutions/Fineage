/// <summary>
/// Interlude <c>LineagePawn.GetCurWaitAnimName()</c> / <c>GetCurMoveAnimName()</c>: the locomotion clip for a stance,
/// weapon and mount. <c>LineageWarrior.AnimateStanding()</c> asks for the wait name every tick and hands it to
/// <c>LoopIfNeeded(name, 1.0, 0.2)</c>, which blends only when the name differs from the clip actually playing.
///
/// That is why the pose is resolved from the <em>current</em> equipment instead of reacting to a per-item
/// equip/unequip event: an inventory batch (unequip + equip in one apply) has one final equipment state, so it has
/// exactly one visible pose, and the order of the items inside the batch cannot reach the Animator.
/// </summary>
public static class PlayerLocomotionPose
{
    public const string AtkWaitFamily = "atkwait";
    public const string WaitFamily = "wait";
    public const string WalkFamily = "walk";
    public const string RunFamily = "run";

    /// <summary>
    /// Full animator state name for a locomotion family, e.g. <c>wait_hand</c>, <c>wait_1HS</c>, <c>run_dual</c>.
    /// <paramref name="weaponSuffix"/> is the equip suffix (<see cref="CombatStyleProfile.AnimSuffix"/>: hand / 1HS /
    /// dual / bow / …), the same token <c>AnimationManager.GetEquipAnimName</c> appends to every locomotion name.
    /// Null for a family that is not locomotion, so callers cannot invent a pose.
    /// </summary>
    public static string Resolve(string weaponSuffix, string family)
    {
        if (string.IsNullOrEmpty(family))
            return null;

        switch (family)
        {
            case AtkWaitFamily:
                return AtkWaitFamily + "_" + (weaponSuffix ?? string.Empty);
            case WaitFamily:
                return WaitFamily + "_" + (weaponSuffix ?? string.Empty);
            case WalkFamily:
                return WalkFamily + "_" + (weaponSuffix ?? string.Empty);
            case RunFamily:
                return RunFamily + "_" + (weaponSuffix ?? string.Empty);
            default:
                return null;
        }
    }

    /// <summary>Family (without the equip suffix) that <see cref="Resolve"/> produced; the suffix comes from live gear.</summary>
    public static Animation FamilyOf(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return null;
        if (stateName.StartsWith(RunFamily + "_", System.StringComparison.Ordinal))
            return AnimationNames.RUN;
        if (stateName.StartsWith(WalkFamily + "_", System.StringComparison.Ordinal))
            return AnimationNames.WALK;
        if (stateName.StartsWith(AtkWaitFamily + "_", System.StringComparison.Ordinal))
            return AnimationNames.ATK_WAIT;
        if (stateName.StartsWith(WaitFamily + "_", System.StringComparison.Ordinal))
            return AnimationNames.WAIT;
        return null;
    }

    /// <summary>
    /// Locomotion family of a clip name, e.g. <c>MFighter_m000_b.ao_wait_1HS_MFighter</c> → <c>wait</c>.
    /// Null when the clip is not locomotion (sit, social01, jatk*, CastMid, death …), so those poses are never cut.
    /// This reads the clip the Animator actually plays — a cached recent name can be one transition behind, which is
    /// exactly how a stale <c>wait_Hand</c> survived an equip.
    ///
    /// The authority is the token right after the <c>ao_</c> marker (the sequence marker in every extracted clip
    /// name): <c>ao_SitWait</c> is the seated pose, not a <c>wait</c> variant.
    /// </summary>
    /// <summary>
    /// Weapon suffix token from a locomotion clip name and its resolved family, e.g.
    /// <c>MFighter_m000_b.ao_wait_Hand_MFighter</c> + <c>wait</c> → <c>Hand</c>.
    /// Returns null when <paramref name="clipName"/> is not a locomotion clip for that family.
    /// </summary>
    public static string PlayingWeaponSuffix(string clipName, string family)
    {
        if (string.IsNullOrEmpty(clipName) || string.IsNullOrEmpty(family))
            return null;

        const string marker = ".ao_";
        int at = clipName.IndexOf(marker, System.StringComparison.OrdinalIgnoreCase);
        if (at < 0)
            return null;

        int start = at + marker.Length;
        if (!clipName.Substring(start).StartsWith(family, System.StringComparison.OrdinalIgnoreCase))
            return null;

        int suffixStart = start + family.Length;
        if (suffixStart >= clipName.Length || clipName[suffixStart] != '_')
            return null;

        suffixStart++;
        int suffixEnd = clipName.IndexOf('_', suffixStart);
        return suffixEnd < 0
            ? clipName.Substring(suffixStart)
            : clipName.Substring(suffixStart, suffixEnd - suffixStart);
    }

    public static string PlayingFamily(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;

        const string marker = ".ao_";
        int at = clipName.IndexOf(marker, System.StringComparison.OrdinalIgnoreCase);
        if (at < 0)
            return null;

        int start = at + marker.Length;
        int end = clipName.IndexOf('_', start);
        string token = end < 0 ? clipName.Substring(start) : clipName.Substring(start, end - start);

        string lower = token.ToLowerInvariant();
        switch (lower)
        {
            case AtkWaitFamily:
            case WaitFamily:
            case WalkFamily:
            case RunFamily:
                return lower;
            default:
                return null;
        }
    }
}
