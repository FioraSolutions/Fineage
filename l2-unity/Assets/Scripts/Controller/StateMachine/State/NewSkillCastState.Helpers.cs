using UnityEngine;

public partial class NewSkillCastState : AbstractAttackEvents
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
                EntityActionSkill.ExecutePlayerCast(entity, useSkill, _events, "READY_TO_ACT");
                break;
            case Event.CANCEL:
                MagicSkillPresentation.CancelCastChannel(objectId, "state-cancel");
                break;
            case Event.APPLY_SELF_SKILL:
                if (useSkill.Kind == MagicSkillUseKind.Potion)
                {
                    SetupDurationHelper.FinishPotionUse(_stateMachine, entity, useSkill);
                    break;
                }

                EntityActionSkill.ExecutePlayerCast(entity, useSkill, _events, "APPLY_SELF");
                break;
            case Event.ARRIVED:
                if (_stateMachine.State != PlayerState.PHYSICAL_SKILLS)
                    break;
                PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_IDLE);
                PlayerStatePacketServices.PlayerState.NotifyEvent(Event.ARRIVED);
                break;
        }
    }
}