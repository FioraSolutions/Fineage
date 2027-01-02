using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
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

        if (creature.Identity == null)
        {
            Debug.LogError(
                "[Skill] creature cast without Identity objectId=" +
                (entity.Identity != null ? entity.Identity.Id : 0) +
                " skillId=" + magic.SkillId +
                " on " + (entity != null ? entity.name : "null"));
        }

        int npcId = creature.Identity != null ? creature.Identity.NpcId : 0;
        string sequence = null;
        bool hasCreatureSequence = npcId > 0 &&
            TablePacketServices.MobSkillAnimGrps.NamesBodySequence(npcId, magic.SkillId, out sequence);
        CreatureSequencePlayback bodyPlayback = default;
        bool playBody = false;
        if (hasCreatureSequence)
        {
            if (creature.Identity == null || creature.Animator == null || creature.Animations == null)
            {
                LogCreatureBodySequenceUnavailable(
                    entity, npcId, magic.SkillId, sequence,
                    "identity=" + (creature.Identity != null) + " animator=" + (creature.Animator != null ? creature.Animator.name : "null") +
                    " animations=" + (creature.Animations != null));
            }
            else
            {
                bodyPlayback = new CreatureSequencePlayback(creature.Identity, creature.Animator, creature.Animations);
                bool clipPrepared = CreatureSkillBodyClipApply.TryPrepare(entity, sequence, out _);
                bool stateResolved = TryResolveCreatureAnimatorState(bodyPlayback, sequence, out string resolvedState);
                if (clipPrepared && stateResolved)
                {
                    playBody = true;
                    EntityActionVisual.CancelMove(entity);
                }
                else
                {
                    LogCreatureBodySequenceUnavailable(
                        entity, npcId, magic.SkillId, sequence,
                        "clipPrepared=" + clipPrepared + " stateResolved=" + stateResolved
                        + " animator=" + creature.Animator.name
                        + (stateResolved ? "" : " state=" + (resolvedState ?? "null")));
                }
            }
        }

        SkillExecutionPlan plan = ExecuteCast(entity, magic, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(magic.SkillGrp.Animation), ResolveEvents(entity), "creature-cast");
        if (plan == null)
            return; // ended Broken (logged with id + path)

        if (playBody
            && MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName(sequence, out string playState))
        {
            ApplyCreatureMagicCastBodySpeed(creature.Entity, sequence);
            bodyPlayback.Animations.PlayCreatureAnimation(bodyPlayback.Identity.Id, playState);
        }
    }

    /// <summary>#3027: mob magic cast body clips use matkspd (retail SpAtk* states), not patkspd.</summary>
    static void ApplyCreatureMagicCastBodySpeed(Entity entity, string mobSkillSeqName)
    {
        if (entity == null || entity.Stats == null || entity.Stats.MAtkSpd <= 0)
            return;
        entity.UpdateNpcMAtkSpd((int)entity.Stats.MAtkSpd);
        if (MobSkillAnimgrpSequenceCatalog.TryResolve(mobSkillSeqName, out _, out _, out MobSkillAnimgrpSequenceCatalog.SpeedChannel channel)
            && channel == MobSkillAnimgrpSequenceCatalog.SpeedChannel.PhysicalAttack)
        {
            // Retail atk01 on a magic skill still times from cast speed; Monster_Basic atk01 reads patkspd.
            entity.UpdateNpcMagicCastPatkSpdMirror((int)entity.Stats.MAtkSpd);
        }
    }
}
