
public class NewMagicAttackIntention : IntentionBase
{
    public NewMagicAttackIntention(PlayerStateMachine stateMachine) : base(stateMachine)
    {
    }

    public override void Enter(object arg0)
    {
        if (arg0.GetType() == typeof(MagicSkillUseDto))
        {
            MagicSkillUseDto useSkill = (MagicSkillUseDto)arg0;
            // Debug.Log("NewMagicAttackIntention > use " + useSkill.SkillId);
            if (useSkill.Kind == MagicSkillUseKind.Potion)
            {
                SetupDurationHelper.FinishPotionUse(_stateMachine, _stateMachine.Player, useSkill);
                return;
            }

            int objectId = _stateMachine.Player.Identity.Id;
            ControllerPacketServices.Animations.SetSpTimeAtk(objectId, useSkill.HitTime);
            SkillCastFacing.ApplyLocalHero(_stateMachine.Player, useSkill);

            IfUseSelf(objectId, useSkill);

        }
    }

    private void IfUseSelf(int objectId, MagicSkillUseDto useSkill)
    {
        if (objectId != useSkill.TargetId)
        {

            _stateMachine.ChangeState(PlayerState.MAGIC_SKILLS);
            _stateMachine.NotifyEvent(Event.READY_TO_ACT, useSkill);
        }
        else
        {
            ControllerPacketServices.Targets.SetTarget(new ObjectData(_stateMachine.Player.gameObject), "#ffffff");
            _stateMachine.ChangeState(PlayerState.MAGIC_SKILLS);
            _stateMachine.NotifyEvent(Event.APPLY_SELF_SKILL, useSkill);
        }
    }

    public override void Exit() { }
    public override void Update()
    {

    }
}