/// <summary>
/// Monster_Basic Animator states (exact names, no weapon suffix).
/// </summary>
public enum MonsterAnimState
{
    Wait,
    Walk,
    Run,
    SpAtk01,
    Atk01,
    Death,
    AtkWait,
    /// <summary>spatk02–spatk06, magic*, spwait (MobSkillAnimgrp skill casts).</summary>
    SpAtkSkill,
    SpWait,
    /// <summary>atk02, atk01_1hs, …</summary>
    AtkSkill,
    /// <summary>social01 / social02 skill or idle gestures.</summary>
    SocialGesture,
}
