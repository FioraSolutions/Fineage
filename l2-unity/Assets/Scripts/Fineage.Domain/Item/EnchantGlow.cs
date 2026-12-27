/// <summary>
/// Shared enchant-level clamping and world-unit scale constants.
/// Weapon enchant glow logic lives in <see cref="EnchantEffectTable"/>,
/// <see cref="WeaponGlowSpec"/>, and <see cref="WeaponGlowResolver"/>.
/// </summary>
public static partial class EnchantGlow
{
    public const int MaxLevel = 127;

    /// <summary>Shared L2 world-unit scale via <see cref="L2WorldUnits.UuToUnity"/> (1/52.5 m/UU).</summary>
    public const float UuToMeters = L2WorldUnits.UuToUnity;

    public static int Cap(int level)
    {
        if (level < 0)
            return 0;
        if (level > MaxLevel)
            return MaxLevel;
        return level;
    }
}
