using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    public void Enter(Entity entity, object payload)
    {
        MagicSkillUseDto earlyMagic = payload as MagicSkillUseDto;
        if (entity == null || entity.IsDead() || entity.Identity == null)
            return;

        MagicSkillUseDto magic = earlyMagic;
        if (magic == null)
            return;

        if (TryApplyWeaponCharge(entity, magic))
        {
            return;
        }

        if (magic.Kind == MagicSkillUseKind.Presentation)
        {
            InterludePacketPresentationApply.Apply(entity, magic);
            return;
        }

        if (magic.Kind == MagicSkillUseKind.Potion)
        {
            PlaySkillEffect(entity, magic);
            return;
        }

        bool wasMoving = entity.Identity != null && ControllerPacketServices.Moves != null &&
            ControllerPacketServices.Moves.IsMoving(entity.Identity.Id);
        MagicGaitTrace.Event(entity, "Skill.Enter",
            "skill=" + magic.SkillId +
            " isMagic=" + IsMagicSkill(magic) +
            " hitTime=" + magic.HitTime +
            " wasMoving=" + wasMoving +
            " target=" + magic.TargetId);
        // if (IsWorldNpcOrMonster(entity))
            // MobSkillLog.Begin(entity, magic.SkillId, wasMoving);
        bool keepMove = IsWorldNpcOrMonster(entity);
        // EntityActionCombatLog.LogStep(entity,
            // "SKILL CANCEL_MOVE nick=" + EntityActionCombatLog.NameOf(entity) +
            // " skill=" + magic.SkillId +
            // " wasMoving=" + wasMoving +
            // " keepMove=" + keepMove +
            // " nowL2=" + EntityActionCombatLog.L2(entity.transform.position) +
            // " destL2=" + EntityActionCombatLog.L2(entity.ActionSlot.Destination));
        if (!keepMove)
            EntityActionVisual.CancelMove(entity);

        Entity target = ControllerPacketServices.GameWorld != null
            ? ControllerPacketServices.GameWorld.GetEntityNoLockSync(magic.TargetId)
            : null;
        bool selfCast = entity.Identity != null && entity.Identity.Id == magic.TargetId;

        // A dead target is legal: the zone only emits MagicSkillUse for a cast it accepted, and Interlude resolves
        // corpse targets (CORPSE_MOB / AREA_CORPSE_MOB / PC_BODY: Sweeper, Corpse Life Drain/Burst/Plague, Resurrection)
        // against a body that stays selectable until it decays. Refusing the presentation here made those casts
        // play nothing while the zone still applied them.

        if (!IsWorldNpcOrMonster(entity) && SkillPutsActorInAttackStance(magic, selfCast))
            entity.InCombat = true;
        entity.ActionSlot.Target = target;
        if (target != null)
            entity.AttackTarget = target.transform;

        L2PawnRange.TrySnapUserToPacket(entity, magic.AttackerPos, "Skill pos");
        BeginFacing(entity, magic, target, selfCast);
        BeginVisualLock(entity, magic);

        // EntityActionCombatLog.LogCiPawn(entity,
            // "Skill.Enter nick=" + EntityActionCombatLog.NameOf(entity) +
            // " skill=" + magic.SkillId +
            // " lvl=" + magic.SkillLvl +
            // " magic=" + (magic.SkillGrp != null ? magic.SkillGrp.IsMagic.ToString() : "-") +
            // " hitTime=" + magic.HitTime +
            // " self=" + selfCast +
            // " target=" + EntityActionCombatLog.Describe(target));

        if (ControllerPacketServices.Animations != null && entity.Identity != null && magic.HitTime > 0)
            ControllerPacketServices.Animations.SetSpTimeAtk(entity.Identity.Id, magic.HitTime);

        MagicCastData activeCast = entity.GetMagicCastData();
        if (activeCast != null)
            activeCast.SkillId = magic.SkillId;

        if (entity is not UserEntity)
        {
            // Every world pawn that is not a player is a creature caster, with or without an Animator: the creature context
            // (identity, animator, animation manager) is resolved once here and handed on non-null where a sequence needs it.
            ExecuteCreatureSkill(CreatureSkillContext.Resolve(entity), magic, target);
            return;
        }

        if (selfCast)
            ExecuteSelfSkill(entity, magic);
        else if (IsMagicSkill(magic))
            ExecuteMagicSkill(entity, magic, target);
        else
            ExecutePhysicalSkill(entity, magic);
    }
}
