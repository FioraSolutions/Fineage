using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    /// <summary>
    /// Arms death deferral for a targeted cast so a kill row can arrive after the skill bolt or swing (Power Shot, etc.).
    /// </summary>
    static void ArmSkillHitForTargetedCast(Entity caster, MagicSkillUseDto magic, Entity explicitTarget)
    {
        if (magic == null || caster == null)
            return;
        Entity target = explicitTarget;
        if (target == null)
            target = caster.ActionSlot.Target;
        if (target == null && ControllerPacketServices.GameWorld != null)
            target = ControllerPacketServices.GameWorld.GetEntityNoLockSync(magic.TargetId);
        if (target != null && target != caster && !target.IsDead())
            EntityActionPendingDeath.ArmSkillHit(target, magic.HitTime);
    }

    /// <summary>
    /// The one player cast entry for hero (state machine) and remote users: resolves plan kind, combo, SkillRun, and
    /// <see cref="SkillCastPipelinePacketServices.Pipeline"/> via <see cref="ExecuteCast"/>.
    /// </summary>
    public static SkillExecutionPlan ExecutePlayerCast(
        Entity entity, MagicSkillUseDto magic, AnimationEventsBase events, string entry)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[SkillRun] player cast without caster");
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "[SkillRun] player cast without MagicSkillUse");

        ArmSkillHitForTargetedCast(entity, magic, null);
        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(magic);

        if (kind == SkillPlanKind.Magic)
        {
            if (entry == "magic-cast" || entry == "READY_TO_ACT")
            {
                MagicGaitTrace.Event(entity, "ExecuteMagic-override",
                    "skill=" + magic.SkillId + " race=" + entity.RaceId + " hitTime=" + magic.HitTime);
            }
        }

        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(magic);

        if (kind == SkillPlanKind.Magic && entry == "READY_TO_ACT")
        {
            Debug.Log(
                "[CastSync] READY_TO_ACT skill=" + magic.SkillId +
                " lv=" + magic.SkillLvl +
                " hitMs=" + magic.HitTime +
                " anim=[" + magic.SkillGrp.Animation + "]" +
                " cycle=" + string.Join(",", combo.GetAnimCycle()));
        }

        return ExecuteCast(entity, magic, kind, combo, events, entry);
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

    static void ExecuteSelfSkill(Entity entity, MagicSkillUseDto magic)
    {
        if (magic.Kind == MagicSkillUseKind.Potion)
        {
            SkillVisualEffectDispatch.PlayIfKnown(entity, magic);
            return;
        }

        ExecutePlayerCast(entity, magic, ResolveEvents(entity), "self-cast");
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
    static void ExecuteCreatureSkill(CreatureSkillContext creature, MagicSkillUseDto magic, Entity target)
    {
        Entity entity = creature.Entity;
        SkillExecutionPlanResolver.CastComboOf(magic); // the skillgrp row is required, as for every cast
        if (IsMagicSkill(magic))
            ArmSkillHitForTargetedCast(entity, magic, target);

        SkillExecutionPlan plan = ExecuteCast(entity, magic, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(magic.SkillGrp.Animation), ResolveEvents(entity), "creature-cast");
        if (plan == null)
            return; // ended Broken (logged with id + path); no visuals from stale cast data

        int npcId = creature.Identity.NpcId;
        bool hasCreatureSequence = TablePacketServices.MobSkillAnimGrps.NamesBodySequence(npcId, magic.SkillId, out string sequence);

        if (hasCreatureSequence)
            EntityActionVisual.CancelMove(entity);

        // The retail row names a body sequence: the playback targets resolved at Enter must all be present. Checked
        // before the effect plays, so a creature that cannot play its sequence throws here and spawns no effect.
        CreatureSequencePlayback playback = default;
        if (hasCreatureSequence)
        {
            playback = creature.RequireSequencePlayback(magic, sequence);
            RequireCreatureSkillSequence(playback, magic.SkillId, sequence);
        }

        // Magic and physical creature visuals + combat delivery: SkillExecutor.ExecuteCast after ApplyCastTiming.

        if (hasCreatureSequence)
        {
            playback.Animations.PlayCreatureAnimation(playback.Identity.Id, sequence);
        }
    }
}
