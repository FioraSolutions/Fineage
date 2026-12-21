
using UnityEngine;

public partial class NewSkillCastState : AbstractAttackEvents
{
    public NewSkillCastState(PlayerStateMachine stateMachine) :
        base(stateMachine.GetObjectId(),
            SpecialAnimationNames.GetSkillCastAnimations(),
            stateMachine)
    { }
}