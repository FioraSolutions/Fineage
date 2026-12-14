using System;
using UnityEngine;

/// <summary>
/// Plays the packet presentation (class-change / clan celebration) of a MagicSkillUse that
/// <see cref="MagicSkillPresentation.Classify"/> already resolved into <see cref="MagicSkillUseDto.PresentationKind"/>.
/// Consumes the DTO only; never looks the skill id up again.
/// </summary>
public static class InterludePacketPresentationApply
{
    public static void Apply(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));

        InterludePresentationKind kind = dto.PresentationKind;
        if (!LevelUpCelebrationPresentation.TryPlay(entity, kind, "MagicSkillUse skillId=" + dto.SkillId))
            throw new InvalidOperationException(
                "[PacketPresentation] MagicSkillUse skillId=" + dto.SkillId + " presentation=" + kind +
                " could not play on entity=" + entity.name + " (see the [LevelUpCelebration] error above)");
    }
}
