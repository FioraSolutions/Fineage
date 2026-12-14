using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    static bool IsSkillAnimationNone(MagicSkillUseDto magic)
    {
        if (magic == null)
            return true;
        if (magic.SkillGrp == null)
            return true;
        return SkillExecutionPlanResolver.IsNoBodyAnimation(magic.SkillGrp.Animation);
    }

    /// <summary>
    /// The animation cycle of a cast, from the skillgrp row the DTO carries: the AnimationCombo its tag names, or the explicit
    /// empty cycle when the tag authors no body animation ("None": a valid retail state, not a missing combo). Null only when
    /// the data has no combo for the tag.
    /// </summary>
    static AnimationCombo GetCombo(MagicSkillUseDto magic)
    {
        if (magic == null || magic.SkillGrp == null)
            return null;
        if (SkillExecutionPlanResolver.IsNoBodyAnimation(magic.SkillGrp.Animation))
            return SkillExecutionPlanResolver.NoBodyAnimationCombo(magic.SkillGrp.Animation);
        return TablePacketServices.SkillGrps?.GetAnimComboBySkillId(magic.SkillId, magic.SkillLvl);
    }

    static AnimationEventsBase ResolveEvents(Entity entity)
    {
        if (entity == null || entity.Identity == null || ControllerPacketServices.Animations == null)
            return null;
        return ControllerPacketServices.Animations.GetAnimationEvents(entity.Identity.Id);
    }

    /// <summary>
    /// True when the skill must run through the cast graph: <c>is_magic=1</c> or a skillgrp animation combo
    /// that plays cast/throw clips (see <see cref="SetupDurationHelper.IsCastStyleCombo"/>).
    /// </summary>
    static bool IsMagicSkill(MagicSkillUseDto magic)
    {
        if (magic == null || magic.SkillGrp == null)
            return false;
        return magic.SkillGrp.IsMagic == 1 || SetupDurationHelper.IsCastStyleCombo(magic);
    }

    /// <summary>
    /// Mobius <c>Skill.isBad()</c> — <c>effectPoint &lt; 0 &amp;&amp; targetType != SELF</c>. Creature.onMagicFinalizer
    /// raises the attack stance (<c>clientStartAutoAttack</c> → <c>AutoAttackStart</c> → <c>atkwait</c>) only for a bad
    /// skill, so a self/party buff must not flip the actor into the combat pose.
    /// <para>
    /// skillgrp carries no target type, so SELF is read from the packet: <paramref name="selfCast"/> is true when the
    /// caster is the target, which is what the server sends for Dash (4), Might, Wind Walk and the heals. A bad skill
    /// always targets another object. Potions (skill handler families) are never bad either.
    /// </para>
    /// <para>
    /// Only ever turns the stance on. A cast that is not bad leaves the existing 15 s
    /// <c>AttackStanceTaskManager</c> window alone — the same way Mobius does not send AutoAttackStop on a buff.
    /// </para>
    /// </summary>
    static bool SkillPutsActorInAttackStance(MagicSkillUseDto magic, bool selfCast)
    {
        if (magic == null || selfCast || magic.Kind == MagicSkillUseKind.Potion)
            return false;
        Skillgrp grp = magic.SkillGrp;
        return grp != null && grp.EffectPoint < 0;
    }
}
