
using UnityEngine;

public partial class PlayerStateSpAtkBow : StateMachineBehaviour
{
    static IAnimationManager Animations(Animator animator) =>
        BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager manager)
            ? manager
            : null;
    private float _startTime;
    private float _endTime;
    private float _linearSpeed;
    private bool _isSwitchIdle;

    public string parameterName;
    public string motionName;




}
