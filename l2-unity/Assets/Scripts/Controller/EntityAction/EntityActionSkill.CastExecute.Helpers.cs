using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    static void ExecuteMagicSkill(Entity entity, MagicSkillUseDto magic, Entity target)
    {
        if (magic != null && target != null && target != entity)
            EntityActionPendingDeath.ArmSkillHit(target, magic.HitTime);

        MagicGaitTrace.Event(entity, "ExecuteMagic-override",
            "skill=" + magic.SkillId + " race=" + entity.RaceId + " hitTime=" + magic.HitTime);
        ExecuteMagicCast(entity, magic);
    }

    /// <summary>
    /// The one execution of a magic cast of a world pawn (targeted magic, self magic, the "None" empty plan): a magic skill that
    /// cannot run its cycle (no skillgrp row, no animation combo for its tag, no SkillExecutor) is a data/wiring error, not a
    /// physical skill: the cast channel MagicSkillUse opened is released and it throws with the skill and its data. Returns the
    /// plan, or null when the run ended Broken through the executor's single exit (already logged with id and path).
    /// </summary>
    static SkillExecutionPlan ExecuteMagicCast(Entity entity, MagicSkillUseDto magic)
    {
        AnimationCombo combo = GetCombo(magic);
        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (combo == null || executor == null)
        {
            int objectId = entity.Identity != null ? entity.Identity.Id : 0;
            MagicSkillPresentation.CancelCastChannel(objectId, "magic-cast-no-combo");
            throw new InvalidOperationException(
                "[Skill] magic skill cannot be presented skillId=" + magic.SkillId + " lv=" + magic.SkillLvl +
                " race=" + entity.RaceId + " objectId=" + objectId +
                " anim=[" + (magic.SkillGrp != null ? magic.SkillGrp.Animation : "-") + "]" +
                " combo=" + (combo != null) + " executor=" + (executor != null) +
                " (data: Data/Meta/Skillgrp_Interlude.txt animation tag -> Data/Meta/AnimationCombo_Interlude.txt)");
        }

        return executor.ExecuteCast(magic, entity, SkillPlanKind.Magic, combo, ResolveEvents(entity), out _);
    }

    static void ExecuteSelfSkill(Entity entity, MagicSkillUseDto magic)
    {
        if (magic.Kind == MagicSkillUseKind.Potion)
        {
            SkillVisualEffectDispatch.PlayIfKnown(entity, magic);
            return;
        }

        // Mage self-buffs (is_magic=1): CastMid/CastEnd/MagicNoTarget via override runner.
        if (IsMagicSkill(magic))
        {
            ExecuteMagicCast(entity, magic);
            return;
        }

        // Songs/dances (is_magic=3, anim W=SpAtk05) and physical self skills (Sonic Focus X=SpAtk06)
        // play the skillgrp SpAtk phases. A one-clip override would map that gesture to CastEnd.
        AnimationCombo selfCombo = GetCombo(magic);
        PhysicalSkillPresentation.Play(entity, magic, ResolveEvents(entity));
        SkillVisualEffectDispatch.PlayIfKnown(entity, magic, selfCombo);
    }

    static void PlaySkillEffect(Entity entity, MagicSkillUseDto magic)
    {
        if (entity == null || magic == null)
        {
            return;
        }

        SkillVisualEffectDispatch.PlayIfKnown(entity, magic);
    }

    static bool TryPlayNoneAnimWorldPawnEffect(Entity entity, MagicSkillUseDto magic)
    {
        if (!IsWorldNpcOrMonster(entity) || !IsSkillAnimationNone(magic))
            return false;

        // No body animation ("None"): an empty plan through the one executor entry, so its timing comes from the same
        // resolver and a failure (no skillgrp row, no executor) ends Broken through the single exit.
        SkillExecutionPlan plan = ExecuteMagicCast(entity, magic);
        if (plan == null)
            return true; // ended Broken (logged with id + path); no visuals from stale cast data

        MagicCastData cast = entity.GetMagicCastData();
        int npcId = entity.Identity != null ? entity.Identity.NpcId : 0;
        string sequence;
        bool hasNpcOverride = TablePacketServices.MobSkillAnimGrps.TryGetSequence(
            npcId, magic.SkillId, out sequence);
        if (hasNpcOverride)
            sequence = ResolvePlayableNpcSkillSequence(entity, sequence);

        if (hasNpcOverride)
            EntityActionVisual.CancelMove(entity);

        if (cast != null)
            cast.SpawnShotVisualsImmediately = !hasNpcOverride;

        PlaySkillEffect(entity, magic);


        if (hasNpcOverride &&
            ControllerPacketServices.Animations != null &&
            entity.Identity != null)
        {
            // MobSkillLog.Play(entity, sequence);
            ControllerPacketServices.Animations.PlayCreatureAnimation(
                entity.Identity.Id, sequence);
        }

        return true;
    }
}
