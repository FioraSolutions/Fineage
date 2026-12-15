using System;

/// <summary>
/// One physical-skill body animation for every cast.
/// The cycle comes from the skillgrp row + AnimationCombo through <see cref="SkillExecutionPlanResolver.CastComboOf"/>.
/// A skill whose skillgrp authors no body animation ("None") is an explicit empty plan. The plan plays each authored entry as
/// it is: a SpAtk swing as its combat state, any other authored gesture (M = PicItem, Y = ShieldAtk) as its own clip on the cast
/// graph. The basic-attack swing is not a substitute.
/// </summary>
public static class PhysicalSkillPresentation
{
    public static void Play(Entity entity, MagicSkillUseDto magic, AnimationEventsBase events)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "physical skill presentation: no caster");
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "physical skill presentation: no MagicSkillUse");

        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(magic);
        EntityActionSkill.ExecuteCast(entity, magic, SkillPlanKind.Physical, combo, events, "physical-cast");
    }
}
