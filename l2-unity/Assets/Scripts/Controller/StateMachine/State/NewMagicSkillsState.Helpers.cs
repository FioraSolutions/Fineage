using UnityEngine;
using System;

public partial class NewMagicSkillsState  : AbstractAttackEvents
{
    public override void Enter()
    {
        base.Enter();
    }

    public override void HandleEvent(Event evt, object payload = null)
    {
        MagicSkillUseDto useSkill = GetPayload(payload);
        PlayerEntity entity = _stateMachine.Player;
        int objectId = entity.Identity.Id;

        switch (evt)
        {
            case Event.READY_TO_ACT:
                ExecuteMagicCast(useSkill, entity, objectId, "READY_TO_ACT");
                break;
            case Event.CANCEL:
                MagicSkillPresentation.CancelCastChannel(objectId, "state-cancel");
                break;
            case Event.APPLY_SELF_SKILL:
            {
                if (useSkill.Kind == MagicSkillUseKind.Potion)
                {
                    SetupDurationHelper.FinishPotionUse(_stateMachine, entity, useSkill);
                    break;
                }

                ExecuteMagicCast(useSkill, entity, objectId, "APPLY_SELF");
                break;
            }
        }
    }

    /// <summary>
    /// The one execution of a magic cast of the hero (targeted READY_TO_ACT and self APPLY_SELF): the skill's animation combo
    /// comes from the skillgrp row the DTO already carries (InitFromNet refuses a cast without one), and a combo or executor
    /// that is missing is a data/wiring error: the cast channel MagicSkillUse opened is released, then it throws with the skill
    /// and the data it is built from.
    /// </summary>
    void ExecuteMagicCast(MagicSkillUseDto useSkill, PlayerEntity entity, int objectId, string entry)
    {
        Skillgrp grp = useSkill.SkillGrp;
        var skillGrps = TablePacketServices.SkillGrps;
        AnimationCombo combo = null;
        if (grp != null)
        {
            // A skill whose skillgrp authors no body animation ("None") is a valid retail state: an explicit empty plan
            // (timing still from the skillgrp row), the same cycle NPC casts without a cast clip run.
            combo = SkillExecutionPlanResolver.IsNoBodyAnimation(grp.Animation)
                ? SkillExecutionPlanResolver.NoBodyAnimationCombo(grp.Animation)
                : skillGrps?.GetAnimComboBySkillId(useSkill.SkillId, useSkill.SkillLvl);
        }

        SkillExecutor executor = SkillExecutorPacketServices.Executor;
        if (grp == null || combo == null || executor == null)
        {
            MagicSkillPresentation.CancelCastChannel(objectId, entry + "-no-combo");
            throw new InvalidOperationException(
                "[MagicSkills] " + entry + " cannot execute skill=" + useSkill.SkillId + " lv=" + useSkill.SkillLvl +
                " objectId=" + objectId + " skillgrp=" + (grp != null) + " anim=[" + (grp != null ? grp.Animation : "-") + "]" +
                " combo=" + (combo != null) + " executor=" + (executor != null) +
                " (data: Data/Meta/Skillgrp_Interlude.txt animation tag -> Data/Meta/AnimationCombo_Interlude.txt)");
        }

        if (entry == "READY_TO_ACT")
        {
            Debug.Log(
                "[CastSync] READY_TO_ACT skill=" + useSkill.SkillId +
                " lv=" + useSkill.SkillLvl +
                " hitMs=" + useSkill.HitTime +
                " anim=[" + grp.Animation + "]" +
                " cycle=" + string.Join(",", combo.GetAnimCycle()));
        }

        executor.ExecuteCast(useSkill, entity, SkillPlanKind.Magic, combo, _events, out _);
    }
}
