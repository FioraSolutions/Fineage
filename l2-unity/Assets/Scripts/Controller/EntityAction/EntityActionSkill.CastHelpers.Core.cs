using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    /// <summary>
    /// What a creature cast plays its body sequence with, resolved once at the skill entry (Enter): the pawn, its identity, its
    /// Animator and the animation manager (each may be absent here). A retail MobSkillAnimgrp sequence requires all of them;
    /// <see cref="RequireSequencePlayback"/> checks that once and returns them non-null, so the playback has no null branch.
    /// </summary>
    readonly struct CreatureSkillContext
    {
        public readonly Entity Entity;
        public readonly EntityIdentity Identity;
        public readonly Animator Animator;
        public readonly IAnimationManager Animations;

        CreatureSkillContext(Entity entity, EntityIdentity identity, Animator animator, IAnimationManager animations)
        {
            Entity = entity;
            Identity = identity;
            Animator = animator;
            Animations = animations;
        }

        public static CreatureSkillContext Resolve(Entity entity)
        {
            Animator animator = entity.Animator != null
                ? entity.Animator
                : entity.GetComponentInChildren<Animator>(true);
            return new CreatureSkillContext(entity, entity.Identity, animator, ControllerPacketServices.Animations);
        }

        /// <summary>
        /// The non-null playback targets of a sequence the retail row names. Anything missing (identity, Animator, animation
        /// manager) means the sequence cannot play: throws with the npc, the skill and the sequence.
        /// </summary>
        public CreatureSequencePlayback RequireSequencePlayback(MagicSkillUseDto magic, string sequence)
        {
            if (Identity == null || Animator == null || Animations == null)
                throw new InvalidOperationException(
                    "[Skill] creature skill sequence cannot play npcId=" + (Identity != null ? Identity.NpcId : 0) +
                    " skillId=" + magic.SkillId + " sequence=[" + sequence + "] on " + Entity.name +
                    " identity=" + (Identity != null) + " animator=" + (Animator != null ? Animator.name : "null") +
                    " animations=" + (Animations != null) +
                    " (data: Data/Meta/MobSkillAnimgrp_Interlude.txt seq_name; wiring: Entity.Identity, the creature's Animator, ControllerPacketServices.Animations)");
            return new CreatureSequencePlayback(Identity, Animator, Animations);
        }
    }

    /// <summary>Identity, Animator and animation manager of a creature sequence playback, all present.</summary>
    readonly struct CreatureSequencePlayback
    {
        public readonly EntityIdentity Identity;
        public readonly Animator Animator;
        public readonly IAnimationManager Animations;

        public CreatureSequencePlayback(EntityIdentity identity, Animator animator, IAnimationManager animations)
        {
            Identity = identity;
            Animator = animator;
            Animations = animations;
        }
    }

    /// <summary>
    /// The sequence a MobSkillAnimgrp row names must exist as a state of the creature's animator. A missing state is missing
    /// data (the sequence, or the creature's animation set) and throws with the npc, the skill and the sequence; the basic
    /// attack is not a substitute.
    /// </summary>
    static void RequireCreatureSkillSequence(CreatureSequencePlayback playback, int skillId, string sequence)
    {
        if (!TryResolveCreatureAnimatorState(playback, sequence, out string stateName))
            throw new InvalidOperationException(
                "[Skill] creature skill sequence missing npcId=" + playback.Identity.NpcId + " skillId=" + skillId +
                " sequence=[" + sequence + "] state=" + stateName + " animator=" + playback.Animator.name +
                " (data: Data/Meta/MobSkillAnimgrp_Interlude.txt seq_name; the creature's animator states)");
    }

    static bool TryResolveCreatureAnimatorState(CreatureSequencePlayback playback, string sequence, out string stateName)
    {
        stateName = sequence;
        if (MonsterAnim.TryResolve(sequence, out string resolved, out _))
            stateName = resolved;
        return playback.Animator.HasState(0, Animator.StringToHash(stateName));
    }

    /// <summary>
    /// Logs once per cast when MobSkillAnimgrp names a body sequence the creature cannot play; the cast still runs.
    /// </summary>
    static void LogCreatureBodySequenceUnavailable(
        Entity entity, int npcId, int skillId, string sequence, string detail)
    {
        Debug.LogError(
            "[Skill] creature MobSkillAnimgrp body sequence unavailable npcId=" + npcId +
            " skillId=" + skillId + " seqName=[" + sequence + "] on " + (entity != null ? entity.name : "null") +
            " " + detail +
            " (data: Data/Meta/MobSkillAnimgrp_Interlude.txt; still running cast timing and visuals)");
    }

    static bool IsWorldNpcOrMonster(Entity entity) =>
        EntityActionVisual.UsesCreatureAnim(entity);
}
