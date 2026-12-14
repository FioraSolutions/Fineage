using System;

/// <summary>
/// One physical-skill body animation for every cast.
/// Phases come from skillgrp + AnimationCombo through <see cref="SkillAnimationResolver"/>.
/// A skill whose skillgrp authors no body animation ("None") is an explicit empty plan; any other tag without SpAtk phases is
/// a data error and throws. The basic-attack swing is not a substitute.
/// </summary>
public static class PhysicalSkillPresentation
{
    public static void Play(Entity entity, MagicSkillUseDto magic, AnimationEventsBase events)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "physical skill presentation: no caster");
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "physical skill presentation: no MagicSkillUse");

        string animTag = magic.SkillGrp != null ? magic.SkillGrp.Animation : null;
        bool noBody = SkillExecutionPlanResolver.IsNoBodyAnimation(animTag);
        string[] stems = noBody ? null : SkillAnimationResolver.GetSpAtkPhaseStems(magic.SkillId, magic.SkillLvl);
        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (executor == null || (!noBody && (stems == null || stems.Length == 0)))
        {
            int objectId = entity.Identity != null ? entity.Identity.Id : 0;
            MagicSkillPresentation.CancelCastChannel(objectId, "physical-no-phases");
            throw new InvalidOperationException(
                "[SkillAnimation] physical skill cannot be presented skillId=" + magic.SkillId +
                " level=" + magic.SkillLvl + " objectId=" + objectId + " animTag=" + (animTag ?? "<null>") +
                " spAtkPhases=" + (stems != null ? stems.Length : 0) + " executor=" + (executor != null) +
                " (data: Data/Meta/Skillgrp_Interlude.txt animation tag -> Data/Meta/AnimationCombo_Interlude.txt SpAtk phases)");
        }

        AnimationCombo combo = noBody
            ? SkillExecutionPlanResolver.NoBodyAnimationCombo(animTag)
            : new AnimationCombo(animTag, stems, string.Empty);
        executor.ExecuteCast(magic, entity, SkillPlanKind.Physical, combo, events, out _);
    }
}
