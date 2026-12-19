using System;
using UnityEngine;

public partial class NewPhysicalSkillsIntention : IntentionBase
{
    public NewPhysicalSkillsIntention(PlayerStateMachine stateMachine) : base(stateMachine)
    {
    }

    public override void Enter(object arg0)
    {
        if (arg0.GetType() == typeof(MagicSkillUseDto))
        {
            MagicSkillUseDto useSkill = (MagicSkillUseDto)arg0;

            if (useSkill.Kind == MagicSkillUseKind.Charge)
            {
                // Backup path: charge must never leave current state (ATTACK/RUN/WALK/IDLE).
                PlayerState prevState = _stateMachine.State;
                Intention prevIntention = _stateMachine.Intention;
                ApplySoulshotCharge(useSkill);
                // Debug.Log(
                    // $"{SS_SM_LOG} Intention backup charge skillId={useSkill.SkillId} " +
                    // $"keepState={prevState} intentionNow={_stateMachine.Intention} " +
                    // $"(prefer GameServerPacketHandler.ApplyWeaponChargeShot)");
                return;
            }


            // Debug.Log("NewPhysicalSkillsIntention > use " + useSkill.SkillId);
            if (useSkill.Kind == MagicSkillUseKind.Potion)
            {
                SetupDurationHelper.FinishPotionUse(_stateMachine, _stateMachine.Player, useSkill);
                return;
            }

            int objectId = _stateMachine.Player.Identity.Id;
            ControllerPacketServices.Animations.SetSpTimeAtk(objectId , useSkill.HitTime);
            SkillCastFacing.ApplyLocalHero(_stateMachine.Player, useSkill);

            IfUseSelf(objectId, useSkill);

        }
    }

    private void ApplySoulshotCharge(MagicSkillUseDto useSkill)
    {
        if (_stateMachine.Player == null) return;

        // The one charge-state change (soulshot vs spiritshot / blessed spiritshot from the DTO's resolved shot family).
        WeaponChargeApply.Apply(_stateMachine.Player, useSkill);
    }
}
