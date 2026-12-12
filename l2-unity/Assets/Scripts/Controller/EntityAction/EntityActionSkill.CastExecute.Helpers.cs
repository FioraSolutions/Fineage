using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    static void ExecuteMagicSkill(Entity entity, MagicSkillUseDto magic, Entity target)
    {
        if (magic != null && target != null && target != entity)
            EntityActionPendingDeath.ArmSkillHit(target, magic.HitTime);

        AnimationCombo combo = GetCombo(magic);
        string raceName = entity.RaceId.ToString();
        if (SkillPresentationCatalog.IsWindStrike(magic.SkillId))
        {
            Debug.Log(
                "[WINDSTRIKE] ExecuteMagic combo=" + (combo != null) +
                " executor=" + (SkillExecutorPacketServices.Executor != null) +
                " skillGrp=" + (magic.SkillGrp != null) +
                " race=" + raceName);
        }
        // A magic skill that cannot run its override clips is a data/wiring error, not a physical skill: nothing else is
        // played in its place.
        if (combo == null || SkillExecutorPacketServices.Executor == null || magic.SkillGrp == null)
        {
            Debug.LogError(
                "[Skill] magic skill cannot be presented skillId=" + magic.SkillId + " lv=" + magic.SkillLvl +
                " race=" + raceName + " attackerId=" + (entity.Identity != null ? entity.Identity.Id : 0) +
                " combo=" + (combo != null) + " executor=" + (SkillExecutorPacketServices.Executor != null) +
                " skillgrp=" + (magic.SkillGrp != null) +
                " (no skillgrp row / animation combo for this skill and race, or no SkillExecutor)");
            return;
        }
        MagicGaitTrace.Event(entity, "ExecuteMagic-override",
            "skill=" + magic.SkillId + " race=" + raceName + " hitTime=" + magic.HitTime);
        // Debug.Log("[MAGIC_SHOT_LOG] CAST override nick=" + EntityActionCombatLog.NameOf(entity) +
            // " skill=" + magic.SkillId +
            // " raceId=" + raceName +
            // " hitTime=" + magic.HitTime);

        SkillExecutorPacketServices.Executor.ExecuteCast(
            magic, entity, SkillPlanKind.Magic, combo, ResolveEvents(entity), out _);
    }

    static void ExecuteSelfSkill(Entity entity, MagicSkillUseDto magic)
    {
        if (SetupDurationHelper.IsUsePotion(magic))
        {
            SkillVisualEffectDispatch.PlayIfKnown(entity, magic);
            return;
        }

        // Mage self-buffs (is_magic=1): CastMid/CastEnd/MagicNoTarget via override runner.
        if (IsMagicSkill(magic))
        {
            AnimationCombo combo = GetCombo(magic);
            if (combo != null && SkillExecutorPacketServices.Executor != null)
            {
                SkillExecutorPacketServices.Executor.ExecuteCast(
                    magic, entity, SkillPlanKind.Magic, combo, ResolveEvents(entity), out _);
                return;
            }
        }

        // Songs/dances (is_magic=3, anim W=SpAtk05) and physical self skills (Sonic Focus X=SpAtk06)
        // play the skillgrp SpAtk phases. A one-clip override would map that gesture to CastEnd.
        AnimationCombo selfCombo = GetCombo(magic);
        PhysicalSkillPresentation.TryPlay(entity, magic, ResolveEvents(entity));
        SkillVisualEffectDispatch.PlayIfKnown(entity, magic, selfCombo);
    }

    static void PlaySkillEffect(Entity entity, MagicSkillUseDto magic)
    {
        bool windstrike = magic != null && SkillPresentationCatalog.IsWindStrike(magic.SkillId);
        if (entity == null || magic == null)
        {
            if (windstrike)
            {
                Debug.Log(
                    "[WINDSTRIKE] PlaySkillEffect abort" +
                    " entity=" + (entity != null) +
                    " magic=" + (magic != null));
            }
            return;
        }

        MagicCastData cast = entity.GetMagicCastData();
        if (windstrike)
        {
            Debug.Log(
                "[WINDSTRIKE] PlaySkillEffect id=4247 cast=" + (cast != null) +
                " immediate=" + (cast != null && cast.SpawnShotVisualsImmediately) +
                " targetId=" + (cast != null ? cast.TargetObjectId : 0));
        }
        SkillVisualEffectDispatch.PlayIfKnown(entity, magic);
        if (windstrike)
            Debug.Log("[WINDSTRIKE] PlaySkillEffect returned");
    }

    static bool TryPlayNoneAnimWorldPawnEffect(Entity entity, MagicSkillUseDto magic)
    {
        bool windstrikeGate = magic != null && SkillPresentationCatalog.IsWindStrike(magic.SkillId);
        if (windstrikeGate)
        {
            Debug.Log(
                "[WINDSTRIKE] TryPlay monster=" + IsWorldNpcOrMonster(entity) +
                " anim='" + (magic.SkillGrp != null ? magic.SkillGrp.Animation : "skillgrp-null") +
                "' none=" + IsSkillAnimationNone(magic) +
                " npcId=" + (entity.Identity != null ? entity.Identity.NpcId : 0));
        }

        if (!IsWorldNpcOrMonster(entity) || !IsSkillAnimationNone(magic))
            return false;

        // No body animation ("None"): an empty plan through the one executor entry, so its timing comes from the same
        // resolver and a failure (no skillgrp row, no executor) ends Broken through the single exit.
        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (executor == null)
        {
            Debug.LogError(
                "[Skill] none-animation cast skillId=" + magic.SkillId + " lv=" + magic.SkillLvl +
                " npcId=" + (entity.Identity != null ? entity.Identity.NpcId : 0) + ": no SkillExecutor");
            return true;
        }

        SkillExecutionPlan plan = executor.ExecuteCast(
            magic, entity, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(magic.SkillGrp != null ? magic.SkillGrp.Animation : null),
            ResolveEvents(entity), out _);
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
