using System;

/// <summary>
/// One shared mapping for retail <c>mobskillanimgrp.seq_name</c> → Monster/Npc_Basic animator state,
/// AnimTween query, and playback speed channel. No per-npc rules.
/// </summary>
public static class MobSkillAnimgrpSequenceCatalog
{
    public enum SpeedChannel
    {
        Locomotion,
        PhysicalAttack,
        MagicCast,
        Gesture,
    }

    /// <summary>Every animator override slot that can be filled from AnimTween for skill rows.</summary>
    public static readonly string[] SkillOverrideSlots =
    {
        "spatk01", "spatk02", "spatk03", "spatk04", "spatk05", "spatk06", "spatk04_2hs",
        "social01", "social02", "spwait",
        "atk02", "atk01_1hs", "magic02_1hs", "magic_1hs",
    };

    public static bool TryNormalizeSeqName(string seqName, out string normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(seqName))
            return false;
        normalized = seqName.Trim();
        if (string.Equals(normalized, "Wait", StringComparison.Ordinal))
            normalized = "wait";
        else
            normalized = normalized.ToLowerInvariant();
        return true;
    }

    /// <summary>AnimTween.txt sequence key (case-insensitive match via <see cref="AnimTweenTable.TryResolveExactSequence"/>).</summary>
    public static bool TryAnimTweenQuery(string seqName, out string query)
    {
        query = null;
        if (!TryNormalizeSeqName(seqName, out string normalized))
            return false;

        if (normalized == "spwait01")
        {
            query = "spwait01";
            return true;
        }

        query = normalized;
        return true;
    }

    /// <summary>Animator state name on Monster_Basic / Npc_Basic.</summary>
    public static bool TryAnimatorStateName(string seqName, out string stateName)
    {
        stateName = null;
        if (!TryNormalizeSeqName(seqName, out string normalized))
            return false;

        if (normalized == "spwait01")
        {
            stateName = "spwait";
            return true;
        }

        stateName = normalized;
        return true;
    }

    public static bool TryResolve(string seqName, out string stateName, out MonsterAnimState family, out SpeedChannel speed)
    {
        stateName = null;
        family = default;
        speed = SpeedChannel.Locomotion;

        if (!TryAnimatorStateName(seqName, out stateName))
            return false;

        if (TryResolveBareMonsterState(stateName, out family, out speed))
            return true;

        if (stateName.StartsWith("spatk", StringComparison.Ordinal))
        {
            family = MonsterAnimState.SpAtkSkill;
            speed = SpeedChannel.MagicCast;
            return true;
        }

        if (stateName.StartsWith("social", StringComparison.Ordinal))
        {
            family = MonsterAnimState.SocialGesture;
            speed = SpeedChannel.Gesture;
            return true;
        }

        if (stateName.StartsWith("magic", StringComparison.Ordinal))
        {
            family = MonsterAnimState.SpAtkSkill;
            speed = SpeedChannel.MagicCast;
            return true;
        }

        if (stateName.StartsWith("atk", StringComparison.Ordinal))
        {
            family = stateName == "atk01" ? MonsterAnimState.Atk01 : MonsterAnimState.AtkSkill;
            speed = SpeedChannel.PhysicalAttack;
            return true;
        }

        if (stateName == "spwait")
        {
            family = MonsterAnimState.SpWait;
            speed = SpeedChannel.MagicCast;
            return true;
        }

        return false;
    }

    static bool TryResolveBareMonsterState(string stateName, out MonsterAnimState family, out SpeedChannel speed)
    {
        family = default;
        speed = SpeedChannel.Locomotion;
        if (string.Equals(stateName, MonsterAnim.Wait, StringComparison.OrdinalIgnoreCase))
            family = MonsterAnimState.Wait;
        else if (string.Equals(stateName, MonsterAnim.Walk, StringComparison.OrdinalIgnoreCase))
            family = MonsterAnimState.Walk;
        else if (string.Equals(stateName, MonsterAnim.Run, StringComparison.OrdinalIgnoreCase))
            family = MonsterAnimState.Run;
        else if (string.Equals(stateName, MonsterAnim.SpAtk01, StringComparison.OrdinalIgnoreCase))
        {
            family = MonsterAnimState.SpAtk01;
            speed = SpeedChannel.MagicCast;
            return true;
        }
        else if (string.Equals(stateName, MonsterAnim.Atk01, StringComparison.OrdinalIgnoreCase))
        {
            family = MonsterAnimState.Atk01;
            speed = SpeedChannel.PhysicalAttack;
            return true;
        }
        else if (string.Equals(stateName, MonsterAnim.Death, StringComparison.OrdinalIgnoreCase))
            family = MonsterAnimState.Death;
        else if (string.Equals(stateName, MonsterAnim.AtkWait, StringComparison.OrdinalIgnoreCase))
            family = MonsterAnimState.AtkWait;
        else
            return false;

        return true;
    }

    public static bool IsOneShot(MonsterAnimState family)
    {
        if (MonsterAnim.IsOneShot(family))
            return true;
        return family == MonsterAnimState.SpAtkSkill
            || family == MonsterAnimState.AtkSkill
            || family == MonsterAnimState.SocialGesture;
    }

    /// <summary>Magic creature cast body rows use cast speed even when the retail row says atk01.</summary>
    public static bool CreatureMagicCastUsesCastSpeed(string seqName)
    {
        if (!TryResolve(seqName, out _, out _, out SpeedChannel speed))
            return true;
        return speed == SpeedChannel.MagicCast || speed == SpeedChannel.Gesture;
    }
}