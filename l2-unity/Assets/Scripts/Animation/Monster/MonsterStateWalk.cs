using System.Collections.Generic;
using UnityEngine;

public class MonsterStateWalk : StateMachineBehaviour
{
    static IAnimationManager Animations(Animator animator) => BaseAnimationController.RequireAnimationManager(animator);
    public string parameterName;
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) {
        int objectId = AnimatorUtils.GetObjectId(animator);
        Animations(animator).StopMonsterCurrentAnimation(objectId , parameterName);
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) {

    }

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) {

    }
}
