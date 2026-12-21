using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    static void BeginVisualLock(Entity entity, MagicSkillUseDto magic)
    {
        UserEntity user = entity as UserEntity;
        if (user == null)
            return;

        float durationSec = magic != null && magic.HitTime > 0
            ? magic.HitTime / 1000f
            : 0.4f;
        user.BeginAttackVisual(durationSec);
    }

    static void ExecutePhysicalSkill(Entity entity, MagicSkillUseDto magic)
    {
        if (magic != null && entity != null)
        {
            Entity target = entity.ActionSlot.Target;
            if (target == null && ControllerPacketServices.GameWorld != null)
                target = ControllerPacketServices.GameWorld.GetEntityNoLockSync(magic.TargetId);
            if (target != null && target != entity)
                EntityActionPendingDeath.ArmSkillHit(target, magic.HitTime);
        }

        PhysicalSkillPresentation.Play(entity, magic, ResolveEvents(entity));
        // Visuals and combat delivery: SkillExecutor.ExecuteCast + SkillCastPipeline (after ApplyCastTiming).
    }
}
