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
    /// The one execution of a cast through the hero state machine or a world pawn, magic or physical: the animation combo comes
    /// from <see cref="SkillExecutionPlanResolver.CastComboOf"/> (a missing skillgrp row or combo throws with the skill and its
    /// data), and a missing SkillExecutor is a wiring error: the cast channel MagicSkillUse opened is released, then it throws.
    /// Returns the plan, or null when the run ended Broken through the executor's single exit (already logged with id and path).
    /// </summary>
    public static SkillExecutionPlan ExecuteCast(Entity entity, MagicSkillUseDto magic, SkillPlanKind kind,
        AnimationCombo combo, AnimationEventsBase events, string entry)
    {
        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (executor == null)
        {
            int objectId = entity.Identity != null ? entity.Identity.Id : 0;
            MagicSkillPresentation.CancelCastChannel(objectId, entry + "-no-executor");
            throw new InvalidOperationException(
                "[Skill] " + entry + " cannot execute skill=" + magic.SkillId + " lv=" + magic.SkillLvl +
                " objectId=" + objectId + ": no SkillExecutor is registered");
        }

        return executor.ExecuteCast(magic, entity, kind, combo, events, out _);
    }

    static SkillExecutionPlan ExecuteMagicCast(Entity entity, MagicSkillUseDto magic) =>
        ExecuteCast(entity, magic, SkillPlanKind.Magic, SkillExecutionPlanResolver.CastComboOf(magic), ResolveEvents(entity), "magic-cast");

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

    /// <summary>
    /// Every cast of a world NPC or monster. The player cast slots and player race override clips describe player bodies only
    /// (the race clip table has the 14 player bodies); a creature body plays the sequence its retail MobSkillAnimgrp row names
    /// (Data/Meta/MobSkillAnimgrp_Interlude.txt), whatever its skillgrp animation tag is. The cast plan itself is the explicit
    /// no-body cycle, so its timing still comes from the skillgrp row through the one executor. A creature cast without a
    /// MobSkillAnimgrp row plays no body animation: only its effect and the cast timing (a legal retail state, not an error).
    /// </summary>
    static void ExecuteCreatureSkill(Entity entity, MagicSkillUseDto magic, Entity target)
    {
        SkillExecutionPlanResolver.CastComboOf(magic); // the skillgrp row is required, as for every cast
        bool magicSkill = IsMagicSkill(magic);
        if (magicSkill && magic.TargetId != 0 && target != null && target != entity)
            EntityActionPendingDeath.ArmSkillHit(target, magic.HitTime);

        SkillExecutionPlan plan = ExecuteCast(entity, magic, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(magic.SkillGrp.Animation), ResolveEvents(entity), "creature-cast");
        if (plan == null)
            return; // ended Broken (logged with id + path); no visuals from stale cast data

        int npcId = entity.Identity != null ? entity.Identity.NpcId : 0;
        string sequence;
        // A row whose seq_name is empty (retail: npc 31863, skills 4262-4266) authors no sequence: no body animation.
        bool hasCreatureSequence = TablePacketServices.MobSkillAnimGrps.TryGetSequence(npcId, magic.SkillId, out sequence) &&
            !string.IsNullOrWhiteSpace(sequence);

        if (hasCreatureSequence)
            EntityActionVisual.CancelMove(entity);

        MagicCastData cast = entity.GetMagicCastData();
        if (cast != null)
            cast.SpawnShotVisualsImmediately = !hasCreatureSequence;

        if (magicSkill)
            PlaySkillEffect(entity, magic);
        else
        {
            SkillVisualEffectDispatch.PlayIfKnown(entity, magic, GetCombo(magic));
            ArmPhysicalSkillHit(entity, magic);
        }

        if (hasCreatureSequence)
        {
            // The retail row names a body sequence: not playing it is a wiring error, never a silent no-body.
            if (entity.Identity == null || ControllerPacketServices.Animations == null)
                throw new InvalidOperationException(
                    "[Skill] creature skill sequence cannot play npcId=" + npcId + " skillId=" + magic.SkillId +
                    " sequence=[" + sequence + "] identity=" + (entity.Identity != null) +
                    " animations=" + (ControllerPacketServices.Animations != null) +
                    " (wiring: ControllerPacketServices.Animations / Entity.Identity)");
            RequireCreatureSkillSequence(entity, npcId, magic.SkillId, sequence);
            ControllerPacketServices.Animations.PlayCreatureAnimation(entity.Identity.Id, sequence);
        }
    }
}
