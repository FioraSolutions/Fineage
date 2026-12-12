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
            {
                Skillgrp readyGrp = useSkill.SkillGrp
                    ?? TablePacketServices.SkillGrps?.GetSkill(useSkill.SkillId, useSkill.SkillLvl);
                AnimationCombo readyCombo = TablePacketServices.SkillGrps != null
                    ? TablePacketServices.SkillGrps.GetAnimComboBySkillId(useSkill.SkillId, useSkill.SkillLvl)
                    : null;
                string animTag = readyGrp != null ? readyGrp.Animation : "-";
                string cycleDump = readyCombo != null
                    ? string.Join(",", readyCombo.GetAnimCycle() ?? System.Array.Empty<string>())
                    : "-";
                string animatorName = "-";
                try
                {
                    var ctrl = ControllerPacketServices.Animations?.GetRegisteredController(objectId);
                    animatorName = ctrl != null ? ctrl.GetAnimatorName() : "no-ctrl";
                }
                catch (System.Exception) { animatorName = "err"; }

                if (readyCombo == null || SkillExecutorPacketServices.Executor == null)
                {
                    Debug.LogWarning(
                        "[MagicSkills] READY_TO_ACT FAIL skill=" + useSkill.SkillId +
                        " lv=" + useSkill.SkillLvl +
                        " hit=" + useSkill.HitTime +
                        " grp=" + (readyGrp != null) +
                        " anim=[" + animTag + "]" +
                        " combo=" + (readyCombo != null) +
                        " executor=" + (SkillExecutorPacketServices.Executor != null) +
                        " animator=" + animatorName);
                    MagicSkillPresentation.CancelCastChannel(objectId, "ready-to-act-no-combo");
                    break;
                }

                Debug.Log(
                    "[CastSync] READY_TO_ACT skill=" + useSkill.SkillId +
                    " lv=" + useSkill.SkillLvl +
                    " hitMs=" + useSkill.HitTime +
                    " anim=[" + animTag + "]" +
                    " cycle=" + cycleDump +
                    " animator=" + animatorName);

                SkillExecutorPacketServices.Executor.ExecuteCast(
                    useSkill, entity, SkillPlanKind.Magic, readyCombo, _events, out _);
                break;
            }
            case Event.CANCEL:
                MagicSkillPresentation.CancelCastChannel(objectId, "state-cancel");
                break;
            case Event.APPLY_SELF_SKILL:
            {
                if (SetupDurationHelper.IsUsePotion(useSkill))
                {
                    SetupDurationHelper.FinishPotionUse(_stateMachine, entity, useSkill);
                    break;
                }

                AnimationCombo selfCombo = TablePacketServices.SkillGrps != null
                    ? TablePacketServices.SkillGrps.GetAnimComboBySkillId(useSkill.SkillId, useSkill.SkillLvl)
                    : null;
                if (selfCombo == null || SkillExecutorPacketServices.Executor == null)
                {
                    Debug.LogWarning(
                        "[MagicSkills] APPLY_SELF missing combo/executor skill=" + useSkill.SkillId +
                        " lv=" + useSkill.SkillLvl);
                    break;
                }

                SkillExecutorPacketServices.Executor.ExecuteCast(
                    useSkill, entity, SkillPlanKind.Magic, selfCombo, _events, out _);
                break;
            }

        }
    }
}
