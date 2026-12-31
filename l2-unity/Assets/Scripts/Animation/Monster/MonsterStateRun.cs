using System.Collections.Generic;
using UnityEngine;

public class MonsterStateRun : MonsterStateBase
{
    static IAnimationManager Animations(Animator animator) => BaseAnimationController.RequireAnimationManager(animator);
    public string parameterName;
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        Animations(animator).StopMonsterCurrentAnimation(AnimatorUtils.GetObjectId(animator), parameterName);
    }


    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) {
 
    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) {

    }

   
}
