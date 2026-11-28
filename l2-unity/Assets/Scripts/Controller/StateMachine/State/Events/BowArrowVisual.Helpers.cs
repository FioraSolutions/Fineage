using UnityEngine;
using System;

public sealed partial class BowArrowVisual
{
    static bool IsBowSkillShot(UserEntity user, string animName)
    {
        return user != null
            && CombatStyleEntity.From(user).IsRanged
            && !string.IsNullOrEmpty(animName)
            && animName.StartsWith("SpAtk", StringComparison.OrdinalIgnoreCase);
    }

    static Transform ResolveAimTarget(Entity entity)
    {
        if (entity == null)
            return null;
        if (entity.AttackTarget != null)
            return entity.AttackTarget;
        if (entity.ActionSlot != null && entity.ActionSlot.Target != null)
            return entity.ActionSlot.Target.transform;
        return entity.Target;
    }
}