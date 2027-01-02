/// <summary>
/// Whether composite playback is owned by the skill-cast visual pipeline (requires
/// <see cref="SkillCastVisualTag"/>), a standalone melee hit impact from
/// <see cref="EffectManager.PlayerImpactEffect"/>, or a weapon soulshot / shot composite from
/// <see cref="EffectManager.PlayEffect"/>.
/// </summary>
public enum CompositeEffectVisualOwnership
{
    SkillCastPipeline = 0,
    StandaloneMeleeImpact = 1,
    StandaloneWeaponShot = 2,
}