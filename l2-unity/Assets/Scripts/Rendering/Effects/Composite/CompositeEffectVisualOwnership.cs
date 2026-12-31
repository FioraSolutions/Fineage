/// <summary>
/// Whether composite playback is owned by the skill-cast visual pipeline (requires
/// <see cref="SkillCastVisualTag"/>) or is a standalone melee hit impact from
/// <see cref="EffectManager.PlayerImpactEffect"/>.
/// </summary>
public enum CompositeEffectVisualOwnership
{
    SkillCastPipeline = 0,
    StandaloneMeleeImpact = 1,
}