using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    /// <summary>
    /// The sequence a MobSkillAnimgrp row names must exist as a state of the creature's animator. A missing state is missing
    /// data (the sequence, or the creature's animation set) and throws with the npc, the skill and the sequence; the basic
    /// attack is not a substitute.
    /// </summary>
    static void RequireCreatureSkillSequence(Entity entity, int npcId, int skillId, string sequence)
    {
        Animator animator = entity.Animator != null
            ? entity.Animator
            : entity.GetComponentInChildren<Animator>(true);
        if (animator == null)
            throw new InvalidOperationException(
                "[Skill] creature skill sequence cannot play npcId=" + npcId + " skillId=" + skillId +
                " sequence=[" + sequence + "] animator=null on " + entity.name +
                " (data: Data/Meta/MobSkillAnimgrp_Interlude.txt seq_name; the creature has no Animator)");

        string stateName = sequence;
        if (MonsterAnim.TryResolve(sequence, out string resolved, out _))
            stateName = resolved;
        if (!animator.HasState(0, Animator.StringToHash(stateName)))
            throw new InvalidOperationException(
                "[Skill] creature skill sequence missing npcId=" + npcId + " skillId=" + skillId +
                " sequence=[" + sequence + "] state=" + stateName + " animator=" + animator.name +
                " (data: Data/Meta/MobSkillAnimgrp_Interlude.txt seq_name; the creature's animator states)");
    }

    static bool IsWorldNpcOrMonster(Entity entity) =>
        EntityActionVisual.UsesCreatureAnim(entity);
}
