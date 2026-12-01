/// <summary>
/// Per-equipped-weapon combat presentation: anim suffix, range, ranged or melee hit path.
/// Resolved once at equip via <see cref="CombatStyleProfileResolver"/>; gameplay reads fields only.
/// </summary>
public sealed class CombatStyleProfile
{
    public static readonly CombatStyleProfile BareHand = new CombatStyleProfile(
        animSuffix: "hand",
        attackRangeUu: 40,
        isRanged: false,
        isDualAnimSuffix: false,
        isResolved: true);

    public static readonly CombatStyleProfile Unresolved = new CombatStyleProfile(
        animSuffix: string.Empty,
        attackRangeUu: 0,
        isRanged: false,
        isDualAnimSuffix: false,
        isResolved: false);

    public CombatStyleProfile(
        string animSuffix,
        int attackRangeUu,
        bool isRanged,
        bool isDualAnimSuffix,
        bool isResolved)
    {
        AnimSuffix = animSuffix ?? string.Empty;
        AttackRangeUu = attackRangeUu;
        IsRanged = isRanged;
        IsDualAnimSuffix = isDualAnimSuffix;
        IsResolved = isResolved;
    }

    public string AnimSuffix { get; }

    public int AttackRangeUu { get; }

    /// <summary>Bow: facing, and the AttackShot releases an arrow that carries the hit rows.</summary>
    public bool IsRanged { get; }

    /// <summary>Dual-sword jatk timing (suffix dual).</summary>
    public bool IsDualAnimSuffix { get; }

    public bool IsResolved { get; }
}