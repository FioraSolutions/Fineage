using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SetupDurationHelper
{
    public static bool TryGetPlayableCombo(MagicSkillUseDto useSkill, out AnimationCombo combo)
    {
        combo = null;
        if (useSkill == null)
            return false;
        return TryGetPlayableCombo(useSkill.SkillId, useSkill.SkillLvl, out combo);
    }

    public static bool TryGetPlayableCombo(int skillId, int skillLevel, out AnimationCombo combo)
    {
        combo = null;
        if (TablePacketServices.SkillGrps == null)
            return false;

        combo = TablePacketServices.SkillGrps.GetAnimComboBySkillId(skillId, skillLevel);
        if (combo == null)
            return false;

        string[] cycle = combo.GetAnimCycle();
        if (cycle == null)
            return false;

        for (int i = 0; i < cycle.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(cycle[i]))
                continue;
            if (string.Equals(cycle[i].Trim(), "none", StringComparison.OrdinalIgnoreCase))
                continue;
            return true;
        }

        combo = null;
        return false;
    }

    /// <summary>
    /// Skillgrp combos that play a cast/throw cycle (Cast*, MagicThrow, MagicShot, MagicNoTarget)
    /// must use the override/cast runner even when is_magic is 0 (e.g. Sand Bomb animation L).
    /// Mix / SpAtk physical combos stay on the physical path.
    /// </summary>
    public static bool IsCastStyleCombo(MagicSkillUseDto useSkill)
    {
        if (useSkill == null)
            return false;
        return IsCastStyleCombo(useSkill.SkillId, useSkill.SkillLvl);
    }

    public static bool IsCastStyleCombo(int skillId, int skillLevel)
    {
        if (TablePacketServices.SkillGrps == null)
            return false;
        AnimationCombo combo = TablePacketServices.SkillGrps.GetAnimComboBySkillId(skillId, skillLevel);
        return IsCastStyleComboCycle(combo?.GetAnimCycle());
    }

    public static bool IsCastStyleComboCycle(string[] cycle)
    {
        if (cycle == null)
            return false;

        for (int i = 0; i < cycle.Length; i++)
        {
            string name = cycle[i];
            if (string.IsNullOrWhiteSpace(name))
                continue;
            string trimmed = name.Trim();
            if (string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
                continue;
            if (trimmed.StartsWith("Cast", StringComparison.Ordinal) ||
                trimmed.StartsWith("MagicThrow", StringComparison.Ordinal) ||
                trimmed.StartsWith("MagicShot", StringComparison.Ordinal) ||
                trimmed.StartsWith("MagicNoTarget", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static bool IsPickupAnimationPlaying(int objectId)
    {
        if (ControllerPacketServices.Animations == null)
            return false;

        string current = ControllerPacketServices.Animations.GetCurrentAnimationName(objectId);
        return !string.IsNullOrEmpty(current)
            && current.IndexOf("pickup", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
