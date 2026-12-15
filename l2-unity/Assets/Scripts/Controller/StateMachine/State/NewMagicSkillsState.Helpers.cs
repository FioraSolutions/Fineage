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
    /// The one execution of a magic cast of the hero (targeted READY_TO_ACT and self APPLY_SELF), through the shared
    /// <see cref="EntityActionSkill.ExecuteCast"/>; the combo is the shared skillgrp resolution.
    /// </summary>
    void ExecuteMagicCast(MagicSkillUseDto useSkill, PlayerEntity entity, int objectId, string entry)
    {
        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(useSkill);

        if (entry == "READY_TO_ACT")
        {
            Debug.Log(
                "[CastSync] READY_TO_ACT skill=" + useSkill.SkillId +
                " lv=" + useSkill.SkillLvl +
                " hitMs=" + useSkill.HitTime +
                " anim=[" + useSkill.SkillGrp.Animation + "]" +
                " cycle=" + string.Join(",", combo.GetAnimCycle()));
        }

        EntityActionSkill.ExecuteCast(entity, useSkill, SkillPlanKind.Magic, combo, _events, entry);
    }
}
